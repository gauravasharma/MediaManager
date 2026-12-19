using System.Globalization;

namespace ManagePhotos
{
    public static class ProcessFoldersWithMetaData
    {
        // Where a photo/video ended up (or would end up, in a preview), so its sidecar can follow it.
        private record FiledMedia(string TargetFolder, string FiledName, DateTime DateTaken, bool IsImage);

        public static void Process(string pathToSourceFolder , string pathToTargetFolder,bool isDeleteAllowed, bool allowCopy, bool setCorrectDate)
        {
            // A file must never be found as its own duplicate, otherwise the only copy could be deleted.
            if (Utility.FoldersOverlap(pathToSourceFolder, pathToTargetFolder))
            {
                Console.WriteLine("Source and Target folders must not be the same or inside each other. Nothing was processed.");
                return;
            }

            if (!allowCopy)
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
              ProcessAllFolders(folder,pathToTargetFolder, isDeleteAllowed,allowCopy, setCorrectDate);
            }

        }

        private static void ProcessAllFolders(string pathToSourceFolder, string pathToTargetFolder,bool isDeleteAllowed, bool allowCopy, bool setCorrectDate)
        {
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
                return;
            }

            int filesProcessed=0;
            // Photo name without extension -> where it was filed. Sidecars only pair within the same source folder.
            var filed = new Dictionary<string, FiledMedia>(StringComparer.OrdinalIgnoreCase);

            // Photos and videos first, so each sidecar knows where its photo went.
            foreach(FileInfo file in allFiles.Where(Utility.IsMediaFile))
            {
                try
                {
                    var media = ProcessFile(file, pathToTargetFolder, isDeleteAllowed, allowCopy, setCorrectDate);
                    var key = Path.GetFileNameWithoutExtension(file.Name);
                    // A Live Photo has IMG_1234.HEIC and IMG_1234.MOV; the sidecar belongs with the photo.
                    if(!filed.TryGetValue(key, out var existing) || (!existing.IsImage && media.IsImage))
                    {
                        filed[key] = media;
                    }
                    filesProcessed++;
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
                    ProcessSidecar(file, filed, isDeleteAllowed, allowCopy, setCorrectDate);
                    filesProcessed++;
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

            Console.WriteLine($"Total Files Processed: {filesProcessed}");
        }

        private static FiledMedia ProcessFile(FileInfo file, string pathToTargetFolder, bool isDeleteAllowed, bool allowCopy, bool setCorrectDate)
        {
            var dateTaken = Utility.GetDateTaken(file, out bool fromMetadata);
            if(!fromMetadata)
            {
                Console.WriteLine($"No date taken in {file.Name}, using file modified date: {dateTaken}");
            }

            var year = dateTaken.Year.ToString(CultureInfo.InvariantCulture);
            var month = dateTaken.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant();
            var targetFolder = Path.Combine(pathToTargetFolder, year, month);
            var isImage = Utility.IsImageFile(file);

            var existingFile = Utility.FindSameFile(file, targetFolder);
            if(existingFile != null)
            {
                Console.WriteLine($"Already in destination, not copied: {file.FullName} (same as {existingFile})");
                DeleteSource(file, isDeleteAllowed, allowCopy);
                return new FiledMedia(targetFolder, Path.GetFileName(existingFile), dateTaken, isImage);
            }

            var destinationName = Utility.GetFreeFileName(targetFolder, file.Name);

            if(!allowCopy)
            {
                Console.WriteLine($"Preview: {file.FullName} would be copied to {destinationName}");
                return new FiledMedia(targetFolder, Path.GetFileName(destinationName), dateTaken, isImage);
            }

            System.IO.Directory.CreateDirectory(targetFolder);
            Utility.CopyAndVerify(file, destinationName, setCorrectDate ? dateTaken : null);
            Console.WriteLine($"Copied: {file.FullName} to {destinationName}");

            DeleteSource(file, isDeleteAllowed, allowCopy);
            return new FiledMedia(targetFolder, Path.GetFileName(destinationName), dateTaken, isImage);
        }

        // An .AAE/.XMP file holds edits for its photo, so it is filed next to it.
        // If the photo was saved as IMG_1234_D.HEIC, the sidecar is saved as IMG_1234_D.AAE.
        private static void ProcessSidecar(FileInfo file, Dictionary<string, FiledMedia> filed, bool isDeleteAllowed, bool allowCopy, bool setCorrectDate)
        {
            var ownerName = Utility.GetSidecarOwnerName(file);
            if(!filed.TryGetValue(ownerName, out var media))
            {
                Console.WriteLine($"Sidecar without a filed photo, left in source: {file.FullName}");
                return;
            }

            var filedBaseName = Path.GetFileNameWithoutExtension(media.FiledName);
            var sidecarName = filedBaseName.Equals(ownerName, StringComparison.OrdinalIgnoreCase)
                                ? file.Name
                                : filedBaseName + file.Extension;

            var existingFile = Utility.FindSameFile(file, media.TargetFolder);
            if(existingFile != null)
            {
                Console.WriteLine($"Sidecar already in destination, not copied: {file.FullName} (same as {existingFile})");
                DeleteSource(file, isDeleteAllowed, allowCopy);
                return;
            }

            var destinationName = Utility.GetFreeFileName(media.TargetFolder, sidecarName);

            if(!allowCopy)
            {
                Console.WriteLine($"Preview: sidecar {file.FullName} would be copied to {destinationName}");
                return;
            }

            System.IO.Directory.CreateDirectory(media.TargetFolder);
            Utility.CopyAndVerify(file, destinationName, setCorrectDate ? media.DateTaken : null);
            Console.WriteLine($"Copied sidecar: {file.FullName} to {destinationName}");

            DeleteSource(file, isDeleteAllowed, allowCopy);
        }

        private static void DeleteSource(FileInfo file, bool isDeleteAllowed, bool allowCopy)
        {
            if(!isDeleteAllowed) return;

            if(!allowCopy)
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
