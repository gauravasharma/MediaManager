using System.Globalization;

namespace ManagePhotos
{
    public static class ProcessFoldersWithMetaData
    {
        // Where a photo/video ended up (or would end up, in a preview), so its sidecar can follow it.
        private record FiledMedia(string TargetFolder, string FiledName, DateTime DateTaken, bool IsImage);

        public static void Process(string pathToSourceFolder, Options options)
        {
            // A file must never be found as its own duplicate, otherwise the only copy could be deleted.
            if (Utility.FoldersOverlap(pathToSourceFolder, options.TargetFolder))
            {
                Console.WriteLine("Source and Target folders must not be the same or inside each other. Nothing was processed.");
                return;
            }

            if (!options.AllowCopy)
            {
                Console.WriteLine("Preview only: no files will be copied, changed or deleted.");
            }

            var listOfSources = new List<string>{pathToSourceFolder};
            listOfSources.AddRange(Utility.GetSubDirectories(pathToSourceFolder));

            Console.WriteLine("List of all Folders");
            foreach(var source in listOfSources)
            {
              Console.WriteLine($"{source}");
            }

            foreach(var folder in listOfSources)
            {
              ProcessFolder(folder, options);
            }

        }

        // Files one folder (not its subfolders). Returns the full paths of the source files that are now
        // in the library: copied, or already there. In a preview: the files that would be.
        public static HashSet<string> ProcessFolder(string pathToSourceFolder, Options options)
        {
            var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Console.WriteLine($"Processing Folder:{pathToSourceFolder}");
            DirectoryInfo d = new DirectoryInfo(pathToSourceFolder);

            FileInfo[] allFiles = d.GetFiles()
                                   .Where(x => (x.Attributes & FileAttributes.Hidden) == 0)
                                   .Where(Utility.IsValidFile)
                                   .ToArray();
            Console.WriteLine($"Total Files Found:{allFiles.Length}");

            if(allFiles.Length==0)
            {
                Console.WriteLine("No files found to process.");
                return done;
            }

            // Photo name without extension -> where it was filed. Sidecars only pair within the same source folder.
            var filed = new Dictionary<string, FiledMedia>(StringComparer.OrdinalIgnoreCase);

            // Photos and videos first, so each sidecar knows where its photo went.
            foreach(FileInfo file in allFiles.Where(Utility.IsMediaFile))
            {
                try
                {
                    var media = ProcessFile(file, options);
                    if(media == null) continue;

                    done.Add(file.FullName);
                    var key = Path.GetFileNameWithoutExtension(file.Name);
                    // A Live Photo has IMG_1234.HEIC and IMG_1234.MOV; the sidecar belongs with the photo.
                    if(!filed.TryGetValue(key, out var existing) || (!existing.IsImage && media.IsImage))
                    {
                        filed[key] = media;
                    }
                }
                catch (Exception ex)
                {
                    LogError(file, ex);
                }
            }

            foreach(FileInfo file in allFiles.Where(Utility.IsSidecarFile))
            {
                try
                {
                    if(ProcessSidecar(file, filed, options)) done.Add(file.FullName);
                }
                catch (Exception ex)
                {
                    LogError(file, ex);
                }
            }

            foreach(FileInfo file in allFiles.Where(x => !Utility.IsMediaFile(x) && !Utility.IsSidecarFile(x)))
            {
                Console.WriteLine($"Not a photo/video, left in source: {file.FullName}");
            }

            Console.WriteLine($"Total Files Processed: {done.Count}");
            return done;
        }

        // Returns null when the file is left where it is (newer than the cutoff).
        private static FiledMedia? ProcessFile(FileInfo file, Options options)
        {
            var dateTaken = Utility.GetDateTaken(file, out bool fromMetadata);
            if(!fromMetadata)
            {
                Console.WriteLine($"No date taken in {file.Name}, using file modified date: {dateTaken}");
            }

            if(options.Cutoff.HasValue && dateTaken >= options.Cutoff.Value)
            {
                Console.WriteLine($"Taken {dateTaken:yyyy-MM-dd}, newer than {options.Cutoff.Value:yyyy-MM-dd}, left in source: {file.FullName}");
                return null;
            }

            var year = dateTaken.Year.ToString(CultureInfo.InvariantCulture);
            var month = dateTaken.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant();
            var targetFolder = Path.Combine(options.TargetFolder, year, month);
            var isImage = Utility.IsImageFile(file);

            var existingFile = Utility.FindSameFile(file, targetFolder);
            if(existingFile != null)
            {
                Console.WriteLine($"Already in destination, not copied: {file.FullName} (same as {existingFile})");
                DeleteSource(file, options);
                return new FiledMedia(targetFolder, Path.GetFileName(existingFile), dateTaken, isImage);
            }

            var destinationName = Utility.GetFreeFileName(targetFolder, file.Name);

            if(!options.AllowCopy)
            {
                Console.WriteLine($"Preview: {file.FullName} would be copied to {destinationName}");
                return new FiledMedia(targetFolder, Path.GetFileName(destinationName), dateTaken, isImage);
            }

            System.IO.Directory.CreateDirectory(targetFolder);
            Utility.CopyAndVerify(file, destinationName, options.SetCorrectDate ? dateTaken : null);
            Console.WriteLine($"Copied: {file.FullName} to {destinationName}");

            DeleteSource(file, options);
            return new FiledMedia(targetFolder, Path.GetFileName(destinationName), dateTaken, isImage);
        }

        // An .AAE/.XMP file holds edits for its photo, so it is filed next to it.
        // If the photo was saved as IMG_1234_D.HEIC, the sidecar is saved as IMG_1234_D.AAE.
        // Returns false when the sidecar is left in the source.
        private static bool ProcessSidecar(FileInfo file, Dictionary<string, FiledMedia> filed, Options options)
        {
            var ownerName = Utility.GetSidecarOwnerName(file);
            if(!filed.TryGetValue(ownerName, out var media))
            {
                Console.WriteLine($"Sidecar without a filed photo, left in source: {file.FullName}");
                return false;
            }

            var filedBaseName = Path.GetFileNameWithoutExtension(media.FiledName);
            var sidecarName = filedBaseName.Equals(ownerName, StringComparison.OrdinalIgnoreCase)
                                ? file.Name
                                : filedBaseName + file.Extension;

            var existingFile = Utility.FindSameFile(file, media.TargetFolder);
            if(existingFile != null)
            {
                Console.WriteLine($"Sidecar already in destination, not copied: {file.FullName} (same as {existingFile})");
                DeleteSource(file, options);
                return true;
            }

            var destinationName = Utility.GetFreeFileName(media.TargetFolder, sidecarName);

            if(!options.AllowCopy)
            {
                Console.WriteLine($"Preview: sidecar {file.FullName} would be copied to {destinationName}");
                return true;
            }

            System.IO.Directory.CreateDirectory(media.TargetFolder);
            Utility.CopyAndVerify(file, destinationName, options.SetCorrectDate ? media.DateTaken : null);
            Console.WriteLine($"Copied sidecar: {file.FullName} to {destinationName}");

            DeleteSource(file, options);
            return true;
        }

        private static void DeleteSource(FileInfo file, Options options)
        {
            if(!options.DeleteSource) return;

            if(!options.AllowCopy)
            {
                Console.WriteLine($"Preview: {file.FullName} would be deleted from source.");
                return;
            }

            file.Delete();
            Console.WriteLine($"Deleted from source: {file.FullName}");
        }

        private static void LogError(FileInfo file, Exception ex)
        {
            Console.WriteLine($"Some Error Occurred while moving file with Name : {file.Name}");
            Console.WriteLine($"File Source Path: {file.FullName}");
            Console.WriteLine($"Error Message: {ex.Message}");
        }

    }

}
