namespace ManagePhotos
{
    // Asks for every setting when the app is started without options (for example by double-clicking the .exe).
    // Enter keeps the value shown in [brackets].
    public static class InteractiveSetup
    {
        // Returns null when the user doesn't start the run.
        public static RunSettings? Ask(RunSettings defaults)
        {
            try
            {
                return AskAll(defaults);
            }
            catch (EndOfStreamException)
            {
                Console.WriteLine();
                return null;
            }
        }

        private static RunSettings? AskAll(RunSettings defaults)
        {
            var s = new RunSettings();
            Console.WriteLine("Manage Photos/Videos. Press Enter to keep the value in [brackets].");
            Console.WriteLine();

            var iPhoneNote = IPhoneSource.IsIPhoneConnected() ? "an iPhone is connected" : "no iPhone found right now";
            s.FromIPhone = AskChoice($"Copy from  1 = the iPhone ({iPhoneNote})  2 = a folder", defaults.FromIPhone ? 1 : 2, 2) == 1;

            s.SourceFolder = s.FromIPhone ? defaults.SourceFolder : AskExistingFolder("Source folder", defaults.SourceFolder);
            s.TargetFolder = AskFolder("Library (target) folder", defaults.TargetFolder);

            var months = AskNumber("Only photos/videos taken more than how many months ago? 0 = all", defaults.OlderThanMonths ?? 0);
            s.OlderThanMonths = months > 0 ? months : null;

            s.Preview = AskYesNo("Preview only (nothing is copied, changed or deleted)?", false);
            s.DeleteSource = AskYesNo(s.FromIPhone
                                        ? "Delete from the iPhone once copied? (you confirm again at the end)"
                                        : "Delete from the source folder once copied?",
                                      defaults.DeleteSource);
            s.SetDateTaken = AskYesNo("Set the copies' file dates to the date taken?", defaults.SetDateTaken);

            Console.WriteLine();
            Console.WriteLine("Ready to run:");
            Console.WriteLine($"  From:     {(s.FromIPhone ? "iPhone" : s.SourceFolder)}");
            Console.WriteLine($"  To:       {s.TargetFolder}");
            Console.WriteLine($"  Which:    {(s.OlderThanMonths.HasValue ? $"taken before {s.ToOptions().Cutoff:yyyy-MM-dd} (more than {s.OlderThanMonths} month{(s.OlderThanMonths == 1 ? "" : "s")} ago)" : "everything")}");
            Console.WriteLine($"  Mode:     {(s.Preview ? "preview only" : s.DeleteSource ? "move (copy, then delete the original)" : "copy (keep the original)")}");
            Console.WriteLine();

            return AskYesNo("Start?", true) ? s : null;
        }

        private static string Read(string question, string shownDefault)
        {
            Console.Write($"{question} [{shownDefault}]: ");
            var answer = Console.ReadLine();
            if (answer == null) throw new EndOfStreamException();
            // Strip the quotes Explorer's "Copy as path" adds, and the invisible mark Windows PowerShell adds to piped text.
            return answer.Trim().TrimStart('﻿').Trim().Trim('"').Trim();
        }

        private static bool AskYesNo(string question, bool defaultValue)
        {
            while (true)
            {
                var answer = Read(question + " y/n", defaultValue ? "y" : "n").ToLowerInvariant();
                if (answer == "") return defaultValue;
                if (answer is "y" or "yes") return true;
                if (answer is "n" or "no") return false;
                Console.WriteLine("  Please answer y or n.");
            }
        }

        private static int AskChoice(string question, int defaultValue, int max)
        {
            while (true)
            {
                var answer = Read(question, defaultValue.ToString());
                if (answer == "") return defaultValue;
                if (int.TryParse(answer, out var choice) && choice >= 1 && choice <= max) return choice;
                Console.WriteLine($"  Please type a number from 1 to {max}.");
            }
        }

        private static int AskNumber(string question, int defaultValue)
        {
            while (true)
            {
                var answer = Read(question, defaultValue.ToString());
                if (answer == "") return defaultValue;
                if (int.TryParse(answer, out var number) && number >= 0) return number;
                Console.WriteLine("  Please type a whole number, 0 or more.");
            }
        }

        private static string AskExistingFolder(string question, string defaultValue)
        {
            while (true)
            {
                var answer = Read(question, defaultValue);
                var folder = answer == "" ? defaultValue : answer;
                if (Directory.Exists(folder)) return folder;
                Console.WriteLine($"  Folder not found: {folder}");
            }
        }

        private static string AskFolder(string question, string defaultValue)
        {
            var answer = Read(question, defaultValue);
            var folder = answer == "" ? defaultValue : answer;
            if (!Directory.Exists(folder)) Console.WriteLine($"  {folder} doesn't exist yet; it will be created.");
            return folder;
        }
    }
}
