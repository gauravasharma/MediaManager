namespace ManagePhotos
{
    public static class ProcessFolders
    {
        public static void Process(string pathToSourceFolder , string pathToTargetFolder, bool isDeleteAllowed, bool allowCopy)
        {
            var listOfSources = new List<string>{pathToSourceFolder};
            listOfSources.AddRange(Utility.GetSubDirectories(pathToSourceFolder));

            Console.WriteLine("List of all Folders");
            foreach(var source in listOfSources)
            {
              Console.WriteLine($"{source}");
            }

            foreach(var folder in listOfSources)
            {
              ProcessAllFolders(folder,pathToTargetFolder, isDeleteAllowed,allowCopy);
            }

        }

        private static void ProcessAllFolders(string pathToSourceFolder, string pathToTargetFolder, bool isDeleteAllowed, bool allowCopy)
        {
            Console.WriteLine($"Processing Folder:{pathToSourceFolder}");
            DirectoryInfo d = new DirectoryInfo(pathToSourceFolder);

            FileInfo[] Files = d.GetFiles(); 

            Console.WriteLine("Total Images/Videos Found:" +Files.Count());

            int filesProcessed=0;

            if(Files.Count()>0)
            {
                foreach(FileInfo file in Files)
                {
                    if(!Utility.IsValidFile(file)) continue;
 
                    string fileSourceName = string.Empty;
                    string destinationName = string.Empty;
                    try
                    {

                        var dateTime = file.LastWriteTime;
                        var year = dateTime.Year.ToString();
                        var month = (dateTime.ToString("MMM")).ToUpper();

                        //Check if year&Month folder exits and create if missing
                        Utility.CheckDirectory(pathToTargetFolder, year, month);

                        fileSourceName = $"{pathToSourceFolder}/{file.Name}";
                        destinationName = $"{pathToTargetFolder}/{year}/{month}/{file.Name}";

                        int i = 0;
                        // Check If Same file Already exists
                        bool filesAreSame = Utility.AreFileSame(file, fileSourceName, destinationName);

                        if (!filesAreSame)
                        {
                            while (File.Exists(destinationName))
                            {
                                string dupSuffix = i == 0 ? "D" : $"D{i}";
                                string name = Path.GetFileNameWithoutExtension(fileSourceName);
                                string dupName = $"{name}_{dupSuffix}{file.Extension}";
                                destinationName = $"{pathToTargetFolder}/{year}/{month}/{dupName}";
                                i++;
                            }
                            
                            if(allowCopy){
                                File.Copy(fileSourceName, destinationName);
                                if(isDeleteAllowed && fileSourceName!=destinationName)
                                {
                                    File.Delete(fileSourceName);
                                }
                            }                         
                            Console.WriteLine($"File with Name: {file.Name} from source: {fileSourceName} is processed successfully to path: {destinationName}.");
                        }
                        else
                        {

                            if(isDeleteAllowed && fileSourceName!=destinationName)
                            {
                                File.Delete(fileSourceName);
                                Console.WriteLine($"Duplicate File with Name: {file.Name} from source: {fileSourceName} is deleted from source.");
                            }
                            
                        }

                        filesProcessed++;

                    }
                    catch (Exception ex)
                        {
                            Console.WriteLine($"Some Error Occurred while moving file with Name : {file.Name}");
                            Console.WriteLine($"File Source Path: {fileSourceName}");
                            Console.WriteLine($"Error Message: {ex.Message}");                    
                        } 
                }

                    Console.WriteLine($"Total Files Processed: {filesProcessed}");
            }
            else{
                Console.WriteLine("No files found to process.");
            }
        }

    }

}