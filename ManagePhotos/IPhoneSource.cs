using System.Globalization;
using System.Text.RegularExpressions;
using MediaDevices;

namespace ManagePhotos
{
    // Moves photos and videos straight from a connected iPhone into the library.
    //
    // Windows shows the iPhone as "Internal Storage" with one folder per month (202504_a, 202504_b ...).
    // Files are downloaded in batches to a temporary folder, filed by the normal code (date taken,
    // duplicates, copy check), and only the ones that are now safely in the library are deleted from
    // the phone, at the very end and after confirmation.
    public static class IPhoneSource
    {
        // Photos are grouped with their Live Photo video and edit files, so they stay in the same batch.
        const int GroupsPerBatch = 100;
        // Some files fail on their own (original only in iCloud, for example), so a few failures are skipped.
        // Many in a row usually means the phone is locked or disconnected.
        const int MaxFailuresInARow = 25;

        public static bool IsIPhoneConnected()
        {
            try { return FindIPhone() != null; }
            catch (Exception) { return false; }
        }

        private static MediaDevice? FindIPhone() =>
            (MediaDeviceManager.Instance.GetDevices() ?? [])
                .FirstOrDefault(d => (d.Manufacturer ?? "").Contains("Apple", StringComparison.OrdinalIgnoreCase));

        public static int Process(Options options, bool askBeforeDelete)
        {
            var device = FindIPhone();
            if (device == null)
            {
                Console.WriteLine("No iPhone found. Connect it with a cable, unlock it and tap Trust on the phone.");
                return 1;
            }

            var staging = Path.Combine(Path.GetTempPath(), "ManagePhotos-iPhone");
            if (Utility.FoldersOverlap(staging, options.TargetFolder))
            {
                Console.WriteLine($"Target folder must not be inside {staging}. Nothing was processed.");
                return 1;
            }

            Console.WriteLine($"Connecting to {device.FriendlyName}...");
            device.Connect();
            var movedToLibrary = new List<MediaFileInfo>();
            try
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);

                try
                {
                    CopyToLibrary(device, staging, options, movedToLibrary);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Stopped early: {ex.Message}");
                }

                if (options.AllowCopy)
                {
                    Console.WriteLine($"{movedToLibrary.Count} files from the iPhone are now in the library.");
                    if (options.DeleteSource) DeleteFromPhone(device, movedToLibrary, askBeforeDelete);
                }
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
                device.Disconnect();
            }
            return 0;
        }

        private static void CopyToLibrary(MediaDevice device, string staging, Options options, List<MediaFileInfo> movedToLibrary)
        {
            // Staged files are temporary copies: they are always removed once filed.
            var stagingOptions = options with { DeleteSource = true };
            int failuresInARow = 0;
            int failedDownloads = 0;
            int previewFiles = 0;
            ulong previewBytes = 0;

            foreach (var storage in device.GetRootDirectory().EnumerateDirectories())
            foreach (var folder in storage.EnumerateDirectories().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                // The folder name is the month, so a whole month that is too new is skipped without listing it (listing is slow).
                if (options.Cutoff.HasValue && TryGetFolderMonth(folder.Name, out var monthStart) && monthStart >= options.Cutoff.Value)
                {
                    Console.WriteLine($"Skipping iPhone folder {folder.Name}: newer than {options.Cutoff.Value:yyyy-MM-dd}");
                    continue;
                }

                Console.WriteLine($"Reading iPhone folder {folder.FullName}");
                var groups = folder.EnumerateFiles()
                                   .Where(f => Utility.IsMediaName(f.Name) || Utility.IsSidecarName(f.Name))
                                   .GroupBy(GroupKey, StringComparer.OrdinalIgnoreCase)
                                   .Where(g => IsOldEnough(g, options.Cutoff))
                                   .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                                   .ToList();

                if (!options.AllowCopy)
                {
                    foreach (var file in groups.SelectMany(g => g))
                    {
                        Console.WriteLine($"Preview: would move {file.FullName} ({PhoneDate(file):yyyy-MM-dd}, {file.Length / 1024.0 / 1024.0:N1} MB)");
                        previewFiles++;
                        previewBytes += file.Length;
                    }
                    continue;
                }

                foreach (var batch in groups.Chunk(GroupsPerBatch))
                {
                    var batchFolder = Path.Combine(staging, folder.Name);
                    Directory.CreateDirectory(batchFolder);
                    var stagedToPhone = new Dictionary<string, MediaFileInfo>(StringComparer.OrdinalIgnoreCase);

                    foreach (var file in batch.SelectMany(g => g))
                    {
                        var localPath = Path.Combine(batchFolder, file.Name);
                        try
                        {
                            Download(device, file, localPath);
                            stagedToPhone[localPath] = file;
                            failuresInARow = 0;
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Could not download {file.FullName}, left on the iPhone: {FirstLine(ex.Message)}");
                            failedDownloads++;
                            if (++failuresInARow >= MaxFailuresInARow)
                                throw new IOException($"{MaxFailuresInARow} downloads failed in a row. Is the iPhone still connected and unlocked?");

                            // After a failed read the connection can hand out the previous file's data for the next
                            // files, so it is always reset before reading anything else.
                            device.Disconnect();
                            device.Connect();
                        }
                    }

                    foreach (var done in ProcessFoldersWithMetaData.ProcessFolder(batchFolder, stagingOptions))
                    {
                        movedToLibrary.Add(stagedToPhone[done]);
                    }

                    Directory.Delete(batchFolder, recursive: true);
                }
            }

            if (failedDownloads > 0)
            {
                Console.WriteLine($"{failedDownloads} files could not be read from the iPhone and were left on it.");
                Console.WriteLine("Keep the phone unlocked. If it keeps happening, check Settings > Photos: 'Download and Keep Originals'");
                Console.WriteLine("(instead of 'Optimize iPhone Storage') and 'Transfer to Mac or PC: Keep Originals'.");
            }

            if (!options.AllowCopy)
            {
                Console.WriteLine($"Preview: {previewFiles} files ({previewBytes / 1024.0 / 1024.0 / 1024.0:N2} GB) would be copied from the iPhone.");
                Console.WriteLine("Their year/month folder is decided by the date taken, which is read after downloading.");
                if (options.DeleteSource) Console.WriteLine("Preview: after confirmation, the ones copied would be deleted from the iPhone.");
            }
        }

        private static void DeleteFromPhone(MediaDevice device, List<MediaFileInfo> files, bool askBeforeDelete)
        {
            if (files.Count == 0) return;

            if (askBeforeDelete)
            {
                Console.WriteLine();
                Console.WriteLine($"Delete these {files.Count} files from the iPhone? They are in the library now.");
                Console.WriteLine("If iCloud Photos is on, this also deletes them from iCloud and your other devices.");
                Console.Write("Type yes to delete: ");
                // Windows PowerShell puts an invisible byte-order mark in front of text piped into a program.
                var answer = Console.ReadLine()?.Trim().TrimStart('﻿', 'ï', '»', '¿', '?').Trim();
                if (!string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("Nothing was deleted from the iPhone.");
                    return;
                }
            }

            // Start deleting on a fresh connection, and reset it again after any failure.
            device.Disconnect();
            device.Connect();

            int deleted = 0;
            foreach (var file in files)
            {
                try
                {
                    device.DeleteFile(file.FullName);
                    deleted++;
                    Console.WriteLine($"Deleted from iPhone: {file.FullName}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Could not delete {file.FullName} from the iPhone: {FirstLine(ex.Message)}");
                    device.Disconnect();
                    device.Connect();
                }
            }
            Console.WriteLine($"Deleted {deleted} of {files.Count} files from the iPhone.");
        }

        private static void Download(MediaDevice device, MediaFileInfo file, string localPath)
        {
            try
            {
                using (var output = new FileStream(localPath, FileMode.CreateNew, FileAccess.Write))
                {
                    device.DownloadFile(file.FullName, output);
                }

                var length = new FileInfo(localPath).Length;
                if ((ulong)length != file.Length)
                    throw new IOException($"downloaded {length} bytes, expected {file.Length}");

                // The phone gives no checksum, so also check the data really is this kind of file.
                if (!LooksLikeItsType(localPath))
                    throw new IOException("downloaded data does not match the file type");

                // Used as the date when the file has none inside it (screenshots, saved images).
                if (PhoneDate(file) is DateTime date)
                {
                    File.SetCreationTime(localPath, date);
                    File.SetLastWriteTime(localPath, date);
                }
            }
            catch
            {
                if (File.Exists(localPath)) File.Delete(localPath);
                throw;
            }
        }

        // Checks the first bytes of the file against its extension.
        private static bool LooksLikeItsType(string path)
        {
            var head = new byte[16];
            int read;
            using (var input = File.OpenRead(path)) read = input.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
            var bytes = head[..read];

            bool StartsWith(string ascii, int offset = 0) =>
                bytes.Length >= offset + ascii.Length && bytes.AsSpan(offset, ascii.Length).SequenceEqual(System.Text.Encoding.ASCII.GetBytes(ascii));

            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".jpg": case ".jpeg":
                    return bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
                case ".png":
                    return bytes.Length >= 4 && bytes[0] == 0x89 && StartsWith("PNG", 1);
                case ".gif":
                    return StartsWith("GIF8");
                case ".webp":
                    return StartsWith("RIFF") && StartsWith("WEBP", 8);
                case ".tif": case ".tiff": case ".dng":
                    return StartsWith("II*\0") || StartsWith("MM\0*");
                case ".heic": case ".heif": case ".avif": case ".mp4": case ".m4v":
                    return StartsWith("ftyp", 4);
                case ".mov":
                    return new[] { "ftyp", "wide", "mdat", "moov", "free", "skip" }.Any(atom => StartsWith(atom, 4));
                case ".aae": case ".xmp":
                    var text = System.Text.Encoding.UTF8.GetString(bytes).TrimStart('﻿', ' ', '\t', '\r', '\n');
                    return text.StartsWith('<') || StartsWith("bplist");
                default:
                    return true;
            }
        }

        private static string FirstLine(string message) => message.Split('\n')[0].Trim();

        // IMG_1234.HEIC, IMG_1234.MOV, IMG_1234.AAE and IMG_O1234.AAE all belong together.
        private static string GroupKey(MediaFileInfo file) =>
            Utility.IsSidecarName(file.Name) ? Utility.GetSidecarOwnerName(file.Name) : Path.GetFileNameWithoutExtension(file.Name);

        // A group moves when its oldest file is older than the cutoff (or the phone gives no date).
        private static bool IsOldEnough(IEnumerable<MediaFileInfo> group, DateTime? cutoff)
        {
            if (!cutoff.HasValue) return true;
            var dates = group.Select(PhoneDate).Where(d => d.HasValue).Select(d => d!.Value).ToList();
            return dates.Count == 0 || dates.Min() < cutoff.Value;
        }

        private static DateTime? PhoneDate(MediaFileInfo file) => file.CreationTime ?? file.LastWriteTime ?? file.DateAuthored;

        // "202504_a" -> 1 April 2025.
        private static bool TryGetFolderMonth(string folderName, out DateTime monthStart)
        {
            monthStart = default;
            var match = Regex.Match(folderName, @"^(\d{4})(\d{2})_");
            return match.Success
                && DateTime.TryParseExact(match.Groups[1].Value + match.Groups[2].Value, "yyyyMM",
                                          CultureInfo.InvariantCulture, DateTimeStyles.None, out monthStart);
        }
    }
}
