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
| Keep the original date | The copy's Created and Modified dates are set to the date taken (turn off with `--keep-file-dates`). |
| Edits (`.AAE`) | Filed next to their photo. |

### How the date is chosen

The first date found is used.

- **Photos:** EXIF `DateTimeOriginal`, then `DateTimeDigitized`, then the EXIF `DateTime` (modified) value.
- **Videos:** Apple's QuickTime creation date (local time where it was recorded), then the standard video creation date (stored as UTC and converted to this computer's local time).
- **No date found, or metadata can't be read:** the file's Modified date is used, and a message is logged. This may not be when the picture was taken, so check these lines in a preview run. Screenshots and GIFs often fall into this group.

Month folder names are always in English (`JAN` to `DEC`).

### How duplicates are detected

- A file is "already in the destination" if a file in the calculated year/month folder has **identical contents**, whatever its name.
- A file with the same name but different contents is kept as `name_D`, then `name_D1`, `name_D2` and so on. Existing files are never overwritten.
- The same picture with different metadata or in a different format counts as a different file.
- Other month folders are not searched.

> **Tip:** on the iPhone, set **Settings → Photos → Transfer to Mac or PC** to **Keep Originals**. With **Automatic**, photos are converted to JPG during the copy, and the same photo copied twice may not be identical, so duplicates could be missed.

### Edit files (`.AAE`, `.XMP`)

These hold the edits made on the iPhone (crop, filters and so on).

- A sidecar is filed into the same folder as the photo with the same name in the same source folder. `IMG_O1234.AAE` belongs to `IMG_1234`.
- If the photo was saved as `IMG_1234_D.HEIC`, its sidecar is saved as `IMG_1234_D.AAE`.
- For a Live Photo (`IMG_1234.HEIC` and `IMG_1234.MOV`) the sidecar follows the photo.
- A sidecar whose photo wasn't filed (no photo, or its copy failed) is left in the source.

### How files are copied

Each file is copied to a temporary `.partial` file, compared with the source, dated, and then renamed to its final name. If any of these steps fails, the source file is kept and the error is logged. If only the source deletion fails, both copies remain.

## Running

From the folder containing `ManagePhotos.sln`:

```powershell
dotnet run --project ManagePhotos -- --source C:\PhotosFromPhone --target D:\Album --preview
```

| Option | Meaning |
|---|---|
| `--source <folder>` | Folder holding the files copied from the iPhone. Default `C:\PhotosFromPhone`. |
| `--target <folder>` | Destination library. Default `D:\Album\`. |
| `--preview` | Show what would happen. Nothing is copied, changed or deleted. |
| `--no-delete` | Keep the source files after copying. |
| `--keep-file-dates` | Give copies the source file's dates instead of the date taken. Files already in the destination are never changed. |
| `--help` | Show the options. |

> **Warning:** without options the app uses the defaults above, which **copy and delete**. Started without options (for example by double-clicking the .exe), it waits for Enter before closing.

The source and destination must not be the same folder or be inside each other. If they are, nothing is processed. This check compares folder paths and does not resolve links or junctions.

### Before the first real run

1. Run with `--preview`. Check the proposed year and month folders, especially for a few iPhone photos and videos, and the "No date taken" lines.
2. Run with `--no-delete` on a small batch, and check the copies.
3. Run without `--no-delete` once you're happy with the results.

## File types

| Type | Extensions | Behaviour |
|---|---|---|
| Photos | `.jpg` `.jpeg` `.heic` `.heif` `.png` `.gif` `.dng` `.tif` `.tiff` `.webp` | Filed by date. |
| Videos | `.mp4` `.mov` `.m4v` | Filed by date. |
| Sidecars | `.aae` `.xmp` | Filed next to their photo (see above). |
| Everything else | | Left in the source. |

Hidden files and folders, folders that can't be read, `.DS_Store` and macOS `._name` files are skipped.

## Limitations

- **Preview:** source files are not compared with each other, so duplicates or `_D` names within one batch may differ in the real run.
- **Older imports:** an earlier version could file a photo by its edit date. Importing it again may create a second copy in the month now calculated.

## Code layout

| File in `ManagePhotos/` | Purpose |
|---|---|
| `Program.cs` | Default settings, command-line options and entry point. |
| `ProcessFoldersWithMetaData.cs` | Main processing: filing, sidecars, skipping duplicates and deleting. |
| `Utility.cs` | Date reading, file comparison, copying and folder checks. |

## Testing so far

The app was run on small generated sample files: preview, copy, `_D` renaming, sidecar pairing (including `IMG_O` names and `_D` renames), duplicate detection on a second import, and skipping of junk files. It has not been tested with real iPhone photos or your actual folders, so the date reading from real EXIF and video metadata is still unverified.
