using System.Globalization;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.QuickTime;

namespace ManagePhotos
{
    public static class Utility
    {

        static readonly HashSet<string> imageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase){".jpg",".jpeg",".heic",".heif",".png",".gif",".dng",".tif",".tiff",".webp"};
        static readonly HashSet<string> videoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase){".mp4",".mov",".m4v"};
        static readonly HashSet<string> sidecarExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase){".aae",".xmp"};

        public static List<string> GetSubDirectories(string root)
        {
            var subDir= new List<string>();
            // Get all subdirectories
            string[] subdirectoryEntries = System.IO.Directory.GetDirectories(root);
            // Loop through them to see if they have any other subdirectories
            foreach (string subdirectory in subdirectoryEntries)
            {
                subDir.Add(subdirectory);
                LoadSubDirs(subdirectory, subDir);
            }

            return subDir;
        }

        public static void LoadSubDirs(string dir, List<string> subDir)
        {
            string[] subdirectoryEntries = System.IO.Directory.GetDirectories(dir);
            foreach (string subdirectory in subdirectoryEntries)
            {
                subDir.Add(subdirectory);
                LoadSubDirs(subdirectory, subDir);
            }
        }

        public static bool FoldersOverlap(string first, string second)
        {
            static string Normalize(string path) =>
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;

            var a = Normalize(first);
            var b = Normalize(second);
            return a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsValidFile(FileInfo file)
        {
            return  !(file.Extension == ".DS_Store");
        }

        public static bool IsMediaFile(FileInfo file)
        {
            return imageExtensions.Contains(file.Extension) || videoExtensions.Contains(file.Extension);
        }

        public static bool IsSidecarFile(FileInfo file)
        {
            return sidecarExtensions.Contains(file.Extension);
        }

        public static void CheckDirectory(string pathToTargetFolder, string year, string month)
        {
            System.IO.Directory.CreateDirectory(Path.Combine(pathToTargetFolder, year, month));
        }

        public static bool AreFileSame(FileInfo file,string fileSourceName, string destinationName)
        {
            return File.Exists(destinationName) && IsSameContent(fileSourceName, destinationName);
        }

        // Looks at every file in the month folder, so a copy saved earlier as name_D (or renamed) is also found.
        public static string? FindSameFile(FileInfo file, string targetFolder)
        {
            if (!System.IO.Directory.Exists(targetFolder)) return null;

            return new DirectoryInfo(targetFolder)
                        .EnumerateFiles()
                        .Where(x => x.Length == file.Length)
                        .OrderByDescending(x => x.Name.Equals(file.Name, StringComparison.OrdinalIgnoreCase))
                        .FirstOrDefault(x => IsSameContent(file.FullName, x.FullName))
                        ?.FullName;
        }

        // Returns name.ext, or name_D.ext, name_D1.ext ... so an existing file is never overwritten.
        public static string GetFreeFileName(string targetFolder, string fileName)
        {
            var destinationName = Path.Combine(targetFolder, fileName);
            var name = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);

            for (int i = 0; File.Exists(destinationName); i++)
            {
                string dupSuffix = i == 0 ? "D" : $"D{i}";
                destinationName = Path.Combine(targetFolder, $"{name}_{dupSuffix}{extension}");
            }

            return destinationName;
        }

        // Copies through a temporary file, so a failed copy never looks like a finished one.
        // dateTaken: date to put on the copy; null keeps the dates of the source file.
        public static void CopyAndVerify(FileInfo source, string destinationName, DateTime? dateTaken)
        {
            var temporaryName = $"{destinationName}.{Guid.NewGuid():N}.partial";
            try
            {
                File.Copy(source.FullName, temporaryName);

                if (!IsSameContent(source.FullName, temporaryName))
                    throw new IOException("Copied file does not match the source file.");

                File.SetAttributes(temporaryName, FileAttributes.Normal);
                File.SetCreationTime(temporaryName, dateTaken ?? source.CreationTime);
                File.SetLastWriteTime(temporaryName, dateTaken ?? source.LastWriteTime);

                File.Move(temporaryName, destinationName);
            }
            finally
            {
                if (File.Exists(temporaryName)) File.Delete(temporaryName);
            }
        }

        // Date the photo/video was taken. Falls back to the file modified date when there is none.
        public static DateTime GetDateTaken(FileInfo file, out bool fromMetadata)
        {
            DateTime? dateTaken = null;
            try
            {
                var metadata = ImageMetadataReader.ReadMetadata(file.FullName);
                dateTaken = videoExtensions.Contains(file.Extension)
                                ? GetVideoDate(metadata)
                                : GetImageDate(metadata);
            }
            catch (Exception ex) when (ex is ImageProcessingException || ex is MetadataException)
            {
                Console.WriteLine($"Could not read metadata of {file.Name}: {ex.Message}");
            }

            fromMetadata = dateTaken.HasValue;
            return dateTaken ?? file.LastWriteTime;
        }

        private static DateTime? GetImageDate(IReadOnlyList<MetadataExtractor.Directory> metadata)
        {
            var subIfd = metadata.OfType<ExifSubIfdDirectory>().ToList();
            var ifd0 = metadata.OfType<ExifIfd0Directory>().ToList();

            // In order of preference: when taken, when digitized, and last the "modified" date.
            return GetExifDate(subIfd, ExifDirectoryBase.TagDateTimeOriginal)
                ?? GetExifDate(subIfd, ExifDirectoryBase.TagDateTimeDigitized)
                ?? GetExifDate(ifd0, ExifDirectoryBase.TagDateTime);
        }

        private static DateTime? GetExifDate(IEnumerable<MetadataExtractor.Directory> directories, int tag)
        {
            foreach (var directory in directories)
            {
                if (directory.TryGetDateTime(tag, out var date) && IsRealDate(date)) return date;
            }
            return null;
        }

        private static DateTime? GetVideoDate(IReadOnlyList<MetadataExtractor.Directory> metadata)
        {
            // Written by Apple devices. Holds the local time where the video was recorded plus its UTC offset.
            foreach (var directory in metadata.OfType<QuickTimeMetadataHeaderDirectory>())
            {
                var value = directory.GetObject(QuickTimeMetadataHeaderDirectory.TagCreationDate);
                if (value is DateTime dateTime && IsRealDate(dateTime)) return dateTime;

                var text = value?.ToString();
                string[] formats = { "ddd MMM dd HH:mm:ss zzz yyyy", "yyyy-MM-dd'T'HH:mm:sszzz" };
                if (DateTimeOffset.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact) && IsRealDate(exact.DateTime))
                    return exact.DateTime;
                if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) && IsRealDate(parsed.DateTime))
                    return parsed.DateTime;
            }

            // Standard video header, stored as UTC.
            foreach (var directory in metadata.OfType<QuickTimeMovieHeaderDirectory>())
            {
                if (directory.TryGetDateTime(QuickTimeMovieHeaderDirectory.TagCreated, out var utc) && IsRealDate(utc))
                    return DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
            }

            return null;
        }

        // Unset dates are stored as zero, which reads as year 1 or 1904.
        private static bool IsRealDate(DateTime date) => date.Year >= 1970;

        public static bool IsSameContent(string file1, string file2)
        {
            FileInfo file1Info = new FileInfo(file1);
            FileInfo file2Info = new FileInfo(file2);

            if (file1Info.Length != file2Info.Length)
                return false;

            using FileStream file1Stream = file1Info.OpenRead();
            using FileStream file2Stream = file2Info.OpenRead();

            var buffer1 = new byte[81920];
            var buffer2 = new byte[81920];
            int read;
            while ((read = file1Stream.ReadAtLeast(buffer1, buffer1.Length, throwOnEndOfStream: false)) > 0)
            {
                int read2 = file2Stream.ReadAtLeast(buffer2, buffer2.Length, throwOnEndOfStream: false);
                if (read != read2 || !buffer1.AsSpan(0, read).SequenceEqual(buffer2.AsSpan(0, read2)))
                    return false;
            }
            return true;
        }

    }
}
