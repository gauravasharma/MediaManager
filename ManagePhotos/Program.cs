// See https://aka.ms/new-console-template for more information

using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Codeuctivity;
using ManagePhotos;
using MetadataExtractor;
using SixLabors.ImageSharp.Formats.Tga;


var allowedExtensions= new HashSet<string>(StringComparer.OrdinalIgnoreCase){".jpeg",".png",".gif",".dng",".jpg","jpeg","png","gif","dng","jpg"};
var allowedVvideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase){".mp4",".mov"};

Console.WriteLine("Managing Photos/Videos");

Stopwatch sw = new Stopwatch();

sw.Start();
//string pathToSourceFolder= @"/Users/advika/Desktop/Backup";
//string pathToTargetFolder= @"/Users/advika/Desktop/Target";

string pathToSourceFolder= @"C:\PhotosFromPhone";
string pathToTargetFolder= @"D:\Album\";

bool isDeleteAllowed= true;;
bool allowCopy= true;
bool setCorrectDate= true;

//ProcessFolders.Process(pathToSourceFolder,pathToTargetFolder,isDeleteAllowed,allowCopy);

ProcessFoldersWithMetaData.Process(pathToSourceFolder,pathToTargetFolder,isDeleteAllowed,allowCopy, setCorrectDate);

sw.Stop();
Console.WriteLine($"Total Time taken to process: {sw.Elapsed.TotalMilliseconds}");

Console.WriteLine("Process completed");

Console.ReadLine();



                //Delete not required files from 2024/DEC
                // string tempPath = $"{pathToTargetFolder}/2024/DEC/{file.Name}";
                // if (month != "DEC" && File.Exists(destinationName) && File.Exists(tempPath))
                // {
                //     File.Delete(tempPath);
                //     Console.WriteLine($"Deleting File: {tempPath}");

                // }

                // if (allowedVvideoExtensions.Contains(file.Extension))
                // {
                //     string name = Path.GetFileNameWithoutExtension(fileSourceName);
                //     string dupName1 = $"{name}_D{file.Extension}";
                //     destinationName = $"{pathToTargetFolder}/2024/DEC/{dupName1}";
                //     if (File.Exists(destinationName))
                //     {
                //         File.Delete(destinationName);
                //         Console.WriteLine($"Deleting File: {destinationName}");
                //     }

                //     string dupName2 = $"{name}_D1{file.Extension}";
                //     destinationName = $"{pathToTargetFolder}/2024/DEC/{dupName2}";
                //     if (File.Exists(destinationName))
                //     {
                //         File.Delete(destinationName);
                //         Console.WriteLine($"Deleting File: {destinationName}");
                //     }

                //     string dupName3 = $"{name}_D2{file.Extension}";
                //     destinationName = $"{pathToTargetFolder}/2024/DEC/{dupName3}";
                //     if (File.Exists(destinationName))
                //     {
                //         File.Delete(destinationName);
                //         Console.WriteLine($"Deleting File: {destinationName}");
                //     }
                // }

                // File.Delete(fileSourceName);

