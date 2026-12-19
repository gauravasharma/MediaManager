using System.Text.Json;

namespace ManagePhotos
{
    // What to do in one run. Filled from the command line, or by the questions asked when the app is started
    // without options. The answers are remembered and offered as the defaults next time.
    public class RunSettings
    {
        public bool FromIPhone { get; set; }
        public string SourceFolder { get; set; } = @"C:\PhotosFromPhone";
        public string TargetFolder { get; set; } = @"D:\Album\";
        public int? OlderThanMonths { get; set; }
        public bool DeleteSource { get; set; } = true;
        public bool SetDateTaken { get; set; } = true;

        // Not remembered: after a preview, the real run is the usual next step.
        [System.Text.Json.Serialization.JsonIgnore]
        public bool Preview { get; set; }

        public Options ToOptions()
        {
            DateTime? cutoff = OlderThanMonths > 0 ? DateTime.Today.AddMonths(-OlderThanMonths.Value) : null;
            return new Options(TargetFolder, DeleteSource, !Preview, SetDateTaken, cutoff);
        }

        static string FilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ManagePhotos", "last-settings.json");

        public static RunSettings? LoadLast()
        {
            try
            {
                return File.Exists(FilePath) ? JsonSerializer.Deserialize<RunSettings>(File.ReadAllText(FilePath)) : null;
            }
            catch (Exception)
            {
                return null;  // Unreadable file: start from the built-in defaults.
            }
        }

        public void SaveAsLast()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Could not remember these answers for next time: {ex.Message}");
            }
        }
    }
}
