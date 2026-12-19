using System.Diagnostics;
using ManagePhotos;

// Defaults, used when an option isn't given on the command line.
string pathToSourceFolder = @"C:\PhotosFromPhone";
string pathToTargetFolder = @"D:\Album\";
bool isDeleteAllowed = true;
bool allowCopy = true;
bool setCorrectDate = true;

// Started without options (for example by double-clicking): keep the window open at the end.
bool pauseAtEnd = args.Length == 0 && !Console.IsInputRedirected;

int exitCode = Run();
if (pauseAtEnd)
{
    Console.WriteLine("Press Enter to close.");
    Console.ReadLine();
}
return exitCode;

int Run()
{
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i].ToLowerInvariant())
        {
            case "--source" when i + 1 < args.Length: pathToSourceFolder = args[++i]; break;
            case "--target" when i + 1 < args.Length: pathToTargetFolder = args[++i]; break;
            case "--no-delete": isDeleteAllowed = false; break;
            case "--preview": allowCopy = false; break;
            case "--keep-file-dates": setCorrectDate = false; break;
            case "--help": case "-h": case "/?": PrintUsage(); return 0;
            default:
                Console.WriteLine($"Unknown option, or missing folder after it: {args[i]}");
                PrintUsage();
                return 1;
        }
    }

    if (!Directory.Exists(pathToSourceFolder))
    {
        Console.WriteLine($"Source folder not found: {pathToSourceFolder}");
        return 1;
    }

    Console.WriteLine("Managing Photos/Videos");
    Console.WriteLine($"  Source:          {pathToSourceFolder}");
    Console.WriteLine($"  Target:          {pathToTargetFolder}");
    Console.WriteLine($"  Mode:            {(allowCopy ? "copy" : "preview only")}");
    Console.WriteLine($"  Delete source:   {(isDeleteAllowed ? "yes" : "no")}");
    Console.WriteLine($"  Set date taken:  {(setCorrectDate ? "yes" : "no, keep source file dates")}");

    var sw = Stopwatch.StartNew();
    ProcessFoldersWithMetaData.Process(pathToSourceFolder, pathToTargetFolder, isDeleteAllowed, allowCopy, setCorrectDate);
    sw.Stop();

    Console.WriteLine($"Total time taken to process: {sw.Elapsed:hh\\:mm\\:ss}");
    Console.WriteLine("Process completed");
    return 0;
}

static void PrintUsage()
{
    Console.WriteLine("""
        Usage: ManagePhotos [options]

          --source <folder>    Folder with files copied from the iPhone (default C:\PhotosFromPhone)
          --target <folder>    Photo library (default D:\Album\)
          --preview            Show what would happen; copy, change and delete nothing
          --no-delete          Keep the source files after copying
          --keep-file-dates    Keep the source file dates instead of setting them to the date taken
          --help               Show this help
        """);
}
