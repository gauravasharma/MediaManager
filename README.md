# ManagePhotos

A .NET 9 console app that files photos and videos copied manually from an iPhone into `<destination>\<year>\<MON>\` folders, for example `D:\Album\2023\MAR\`.

## Workflow

1. Copy files from the iPhone to the source folder.
2. Run the app.
3. It files each photo and video into the destination, including files from source subfolders.

## Rules

| Requirement | Behaviour |
|---|---|
| Correct year and month | Based on the date the photo or video was taken. |
| File already in destination | Not copied. |
| Delete enabled | The source file is deleted if it's already in the destination, or after its new copy is checked and saved. |
| Keep the original date | See `setCorrectDate` under [Settings](#settings). |

### How the date is chosen

The first date found is used.

- **Photos:** EXIF `DateTimeOriginal`, then `DateTimeDigitized`, then the EXIF `DateTime` (modified) value.
- **Videos:** Apple's QuickTime creation date (local time where it was recorded), then the standard video creation date (stored as UTC and converted to this computer's local time).
- **No date found:** the file's Modified date is used, and a message is logged. This may not be when the picture was taken.

Month folder names are always in English (`JAN` to `DEC`).

### How duplicates are detected

- A file is "already in the destination" if a file in the calculated year/month folder has **identical contents**, whatever its name.
- A file with the same name but different contents is kept as `name_D`, then `name_D1`, `name_D2` and so on. Existing files are never overwritten.
- The same picture with different metadata or in a different format counts as a different file.
- Other month folders are not searched.

### How files are copied

Each file is copied to a temporary `.partial` file, compared with the source, dated, and then renamed to its final name. If any of these steps fails, the source file is kept and the error is logged. If only the source deletion fails, both copies remain.

## Settings

Settings are near the top of `ManagePhotos/Program.cs`. Rebuild after changing them.

| Setting | Current value | Meaning |
|---|---|---|
| `pathToSourceFolder` | `C:\PhotosFromPhone` | Folder holding the files copied from the iPhone. |
| `pathToTargetFolder` | `D:\Album\` | Destination library. |
| `isDeleteAllowed` | `true` | Delete source files as described above. |
| `allowCopy` | `true` | `false` previews the run: nothing is copied, changed or deleted. |
| `setCorrectDate` | `true` | `true` sets the copy's Created and Modified dates to the chosen date. `false` uses the source file's dates. |

Files already in the destination are never changed.

The source and destination must not be the same folder or be inside each other. If they are, nothing is processed. This check compares folder paths and does not resolve links or junctions.

## File types

| Type | Extensions | Behaviour |
|---|---|---|
| Photos | `.jpg` `.jpeg` `.heic` `.heif` `.png` `.gif` `.dng` `.tif` `.tiff` `.webp` | Filed by date. |
| Videos | `.mp4` `.mov` `.m4v` | Filed by date. |
| Sidecars | `.aae` `.xmp` | Not copied. **Deleted from the source** when both `isDeleteAllowed` and `allowCopy` are `true`. These can hold photo edit information. |
| Everything else | | Left in the source. |

Hidden files are skipped, and `.DS_Store` files are ignored.

## Running

From the folder containing `ManagePhotos.sln`:

```powershell
dotnet run --project ManagePhotos
```

Press Enter to close the app when it finishes.

> **Warning:** delete and copy are currently both turned on.

### Before the first real run

1. Set `allowCopy = false` and run once. Check the proposed year and month folders, especially for a few iPhone photos and videos.
2. Set `allowCopy = true` and `isDeleteAllowed = false`, run on a small batch, and check the copies.
3. Turn deletion back on once you're happy with the results.

## Limitations

- **Preview:** source files are not compared with each other, so duplicates or `_D` names within one batch may differ in the real run.
- **Older imports:** an earlier version could file a photo by its edit date. Importing it again may create a second copy in the month now calculated.
- **Folder access:** a source subfolder that can't be read can stop the whole run.

## Code layout

| File in `ManagePhotos/` | Purpose |
|---|---|
| `Program.cs` | Settings and entry point. |
| `ProcessFoldersWithMetaData.cs` | Main processing: filing, skipping duplicates and deleting. |
| `Utility.cs` | Date reading, file comparison, copying and folder checks. |
| `ProcessFolders.cs` | Older version that files by Modified date. Not called; don't use it. |
| `SetCorrectDate.cs` | Empty placeholder. |

## Testing so far

A scratch copy of the code was built and checked with small generated sample files. It has not been tested with real iPhone photos or your actual folders. The test code is not part of this project.
