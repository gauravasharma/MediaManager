namespace ManagePhotos
{
    /// <param name="TargetFolder">Photo library; files go into TargetFolder\year\MON.</param>
    /// <param name="DeleteSource">Delete the source file once it is safely in the library.</param>
    /// <param name="AllowCopy">false = preview: nothing is copied, changed or deleted.</param>
    /// <param name="SetCorrectDate">Give copies the date taken as their file dates.</param>
    /// <param name="Cutoff">Only files taken before this date are filed; null = all files.</param>
    public record Options(string TargetFolder, bool DeleteSource, bool AllowCopy, bool SetCorrectDate, DateTime? Cutoff);
}
