using System.Globalization;

namespace ManagePhotos
{
    public static class ProcessFoldersWithMetaData
    {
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
                Console.WriteLine("Preview only (allowCopy is false): no files will be copied, changed or deleted.");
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
                                   .ToArray();
            Console.WriteLine($"Total Files Found:{allFiles.Length}");

            if(allFiles.Length==0)
            {
                Console.WriteLine("No files found to process.");
                return;
            }

            int filesProcessed=0;

            foreach(FileInfo file in allFiles)
            {
                if(!Utility.IsValidFile(file)) continue;

                try
                {
                    if(Utility.IsSidecarFile(file))
                    {
                        if(isDeleteAllowed && allowCopy)
                        {
                            file.Delete();
                            Console.WriteLine($"Deleted sidecar file from source: {file.FullName}");
                        }
                        continue;
                    }

                    if(!Utility.IsMediaFile(file))
                    {
                        Console.WriteLine($"Not a photo/video, left in source: {file.FullName}");
                        continue;
                    }

                    ProcessFile(file, pathToTargetFolder, isDeleteAllowed, allowCopy, setCorrectDate);
                    filesProcessed++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Some Error Occurred while moving file with Name : {file.Name}");
                    Console.WriteLine($"File Source Path: {file.FullName}");
                    Console.WriteLine($"Error Message: {ex.Message}");
                }
            }

            Console.WriteLine($"Total Files Processed: {filesProcessed}");
        }

        private static void ProcessFile(FileInfo file, string pathToTargetFolder, bool isDeleteAllowed, bool allowCopy, bool setCorrectDate)
        {
            var dateTaken = Utility.GetDateTaken(file, out bool fromMetadata);
            if(!fromMetadata)
            {
                Console.WriteLine($"No date taken in {file.Name}, using file modified date: {dateTaken}");
            }

            var year = dateTaken.Year.ToString(CultureInfo.InvariantCulture);
            var month = dateTaken.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant();
            var targetFolder = Path.Combine(pathToTargetFolder, year, month);

            var existingFile = Utility.FindSameFile(file, targetFolder);
            if(existingFile != null)
            {
                Console.WriteLine($"Already in destination, not copied: {file.FullName} (same as {existingFile})");
                DeleteSource(file, isDeleteAllowed, allowCopy);
                return;
            }

            var destinationName = Utility.GetFreeFileName(targetFolder, file.Name);

            if(!allowCopy)
            {
                Console.WriteLine($"Preview: {file.FullName} would be copied to {destinationName}");
                return;
            }

            Utility.CheckDirectory(pathToTargetFolder, year, month);
            Utility.CopyAndVerify(file, destinationName, setCorrectDate ? dateTaken : null);
            Console.WriteLine($"Copied: {file.FullName} to {destinationName}");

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

    }

}
