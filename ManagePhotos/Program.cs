using System.Diagnostics;
using ManagePhotos;

// Started without options (for example by double-clicking the .exe): ask for every setting.
bool interactive = args.Length == 0;
bool pauseAtEnd = interactive && !Console.IsInputRedirected;
bool askBeforePhoneDelete = true;

int exitCode = Run();
if (pauseAtEnd)
{
    Console.WriteLine("Press Enter to close.");
    Console.ReadLine();
}
return exitCode;

int Run()
{
    RunSettings? settings;
    if (interactive)
    {
        settings = InteractiveSetup.Ask(RunSettings.LoadLast() ?? new RunSettings());
        if (settings == null)
        {
            Console.WriteLine("Not started. Nothing was done.");
            return 0;
        }
        settings.SaveAsLast();
        Console.WriteLine();
    }
    else
    {
        settings = ParseArguments(args);
        if (settings == null) return 1;
    }

    if (!settings.FromIPhone && !Directory.Exists(settings.SourceFolder))
    {
        Console.WriteLine($"Source folder not found: {settings.SourceFolder}");
        return 1;
    }

    var options = settings.ToOptions();

    Console.WriteLine("Managing Photos/Videos");
    Console.WriteLine($"  Source:            {(settings.FromIPhone ? "connected iPhone" : settings.SourceFolder)}");
    Console.WriteLine($"  Target:            {options.TargetFolder}");
    Console.WriteLine($"  Mode:              {(options.AllowCopy ? "copy" : "preview only")}");
    Console.WriteLine($"  Only taken before: {(options.Cutoff.HasValue ? options.Cutoff.Value.ToString("yyyy-MM-dd") : "no limit")}");
    Console.WriteLine($"  Delete source:     {(options.DeleteSource ? (settings.FromIPhone && askBeforePhoneDelete ? "yes, after you confirm" : "yes") : "no")}");
    Console.WriteLine($"  Set date taken:    {(options.SetCorrectDate ? "yes" : "no, keep source file dates")}");

    var sw = Stopwatch.StartNew();
    int result = 0;
    if (settings.FromIPhone)
        result = IPhoneSource.Process(options, askBeforePhoneDelete);
    else
        ProcessFoldersWithMetaData.Process(settings.SourceFolder, options);
    sw.Stop();

    Console.WriteLine($"Total time taken to process: {sw.Elapsed:hh\\:mm\\:ss}");
    Console.WriteLine("Process completed");
    return result;
}

RunSettings? ParseArguments(string[] arguments)
{
    var s = new RunSettings();
    for (int i = 0; i < arguments.Length; i++)
    {
        switch (arguments[i].ToLowerInvariant())
        {
            case "--source" when i + 1 < arguments.Length: s.SourceFolder = arguments[++i]; break;
            case "--target" when i + 1 < arguments.Length: s.TargetFolder = arguments[++i]; break;
            case "--older-than" when i + 1 < arguments.Length && int.TryParse(arguments[i + 1], out var months) && months >= 0:
                s.OlderThanMonths = months > 0 ? months : null; i++; break;
            case "--from-iphone": s.FromIPhone = true; break;
            case "--yes": askBeforePhoneDelete = false; break;
            case "--no-delete": s.DeleteSource = false; break;
            case "--preview": s.Preview = true; break;
            case "--keep-file-dates": s.SetDateTaken = false; break;
            case "--help": case "-h": case "/?": PrintUsage(); return null;
            default:
                Console.WriteLine($"Unknown option, or missing/invalid value after it: {arguments[i]}");
                PrintUsage();
                return null;
        }
    }
    return s;
}

static void PrintUsage()
{
    Console.WriteLine("""
        Usage: ManagePhotos [options]
        Without options, the app asks for each setting (and remembers your answers for next time).

          --source <folder>    Folder with files copied from the iPhone (default C:\PhotosFromPhone)
          --from-iphone        Read straight from the connected iPhone instead of --source
          --target <folder>    Photo library (default D:\Album\)
          --older-than <N>     Only move photos/videos taken more than N months ago
          --preview            Show what would happen; copy, change and delete nothing
          --no-delete          Keep the source files (or the iPhone's files) after copying
          --yes                Delete from the iPhone without asking first
          --keep-file-dates    Keep the source file dates instead of setting them to the date taken
          --help               Show this help

        Examples:
          ManagePhotos --from-iphone --older-than 12 --preview
          ManagePhotos --from-iphone --older-than 1 --target D:\Album
        """);
}
