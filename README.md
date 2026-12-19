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

## Straight from the iPhone

`--from-iphone` reads from the iPhone connected by cable instead of a folder. Windows shows its photos in month folders such as `Internal Storage\202504_a`.

```powershell
dotnet run --project ManagePhotos -- --from-iphone --older-than 12 --preview
dotnet run --project ManagePhotos -- --from-iphone --older-than 12 --target D:\Album
```

1. Month folders too new for `--older-than` are skipped without being read (reading the list of files on the phone is slow).
2. Files are downloaded in batches to a temporary folder (`%TEMP%\ManagePhotos-iPhone`), each checked for its size and that its data matches its type, then filed exactly like files from a folder.
3. At the end the tool lists how many files are now in the library and asks you to type `yes` before deleting **only those** from the iPhone. `--yes` skips the question; `--no-delete` keeps everything on the phone.

A preview with `--from-iphone` downloads nothing: it lists the files that would move, by the date the phone gives. The year/month folder is decided later, by the date taken inside the file.

> **iCloud:** if iCloud Photos is on, deleting from the iPhone also deletes from iCloud and your other devices.

### Files the iPhone won't hand over

Some files can't be read from the phone. Windows Explorer fails on them too. They are skipped, left on the phone and counted at the end. Seen so far: camera photos shown as `.JPG` and some videos. Usually one of these settings is the cause (Settings → Photos):

- **Optimize iPhone Storage**: older originals are only in iCloud. **Download and Keep Originals** keeps them on the phone.
- **Transfer to Mac or PC: Automatic**: HEIC photos are converted to JPG while being read. **Keep Originals** sends them as they are.

Keep the phone unlocked during the run. After 25 failures in a row the tool stops, because that usually means the phone is locked or disconnected.

After a failed read, the connection can return the *previous* file's data for the next files. The tool always reconnects after a failure, and checks the size and file type of every download, so such data is never saved.

## Running

### By double-clicking (questions)

Started without options, for example by double-clicking `ManagePhotos.exe`, the app asks for each setting:

```
Copy from  1 = the iPhone (an iPhone is connected)  2 = a folder [1]:
Library (target) folder [C:\IPhonePics\Gaurava]:
Only photos/videos taken more than how many months ago? 0 = all [12]:
Preview only (nothing is copied, changed or deleted)? y/n [n]:
Delete from the iPhone once copied? (you confirm again at the end) y/n [y]:
Set the copies' file dates to the date taken? y/n [y]:
```

- Press Enter to keep the value in `[brackets]`. Your answers are remembered for next time in `%APPDATA%\ManagePhotos\last-settings.json`, except "Preview only", which always starts at `n`.
- For a folder, the app also asks for the source folder and asks again until it exists. Paths pasted with quotes (Explorer's "Copy as path") are fine.
- It then shows a summary and asks `Start?`. Answering `n` does nothing.
- When copying from the iPhone with delete on, you still type `yes` at the end before anything is deleted from the phone.
- The window stays open until you press Enter.

### With options

Any option skips the questions. From the folder containing `ManagePhotos.sln`:

```powershell
dotnet run --project ManagePhotos -- --source C:\PhotosFromPhone --target D:\Album --preview
```

| Option | Meaning |
|---|---|
| `--source <folder>` | Folder holding the files copied from the iPhone. Default `C:\PhotosFromPhone`. |
| `--from-iphone` | Read from the connected iPhone instead of `--source`. See above. |
| `--target <folder>` | Destination library. Default `D:\Album\`. |
| `--older-than <N>` | Only move photos and videos taken more than N months ago. Newer ones stay in the source (or on the phone). |
| `--yes` | Delete from the iPhone without asking first. |
| `--preview` | Show what would happen. Nothing is copied, changed or deleted. |
| `--no-delete` | Keep the source files (or the iPhone's files) after copying. |
| `--keep-file-dates` | Give copies the source file's dates instead of the date taken. Files already in the destination are never changed. |
| `--help` | Show the options. |

Options you don't give use the defaults above, which **copy and delete**.

The source and destination must not be the same folder or be inside each other. If they are, nothing is processed. This check compares folder paths and does not resolve links or junctions.

### Before the first real run

1. Run with `--preview`. Check the proposed year and month folders, especially for a few iPhone photos and videos, and the "No date taken" lines.
2. Run with `--no-delete` on a small batch, and check the copies.
3. Run without `--no-delete` once you're happy with the results.

## File types

| Type | Extensions | Behaviour |
|---|---|---|
| Photos | `.jpg` `.jpeg` `.heic` `.heif` `.png` `.gif` `.dng` `.tif` `.tiff` `.webp` `.avif` | Filed by date. |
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
| `Options.cs` | The settings passed to the processing code. |
| `RunSettings.cs` | The settings for one run, and remembering them between runs. |
| `InteractiveSetup.cs` | The questions asked when the app is started without options. |
| `ProcessFoldersWithMetaData.cs` | Main processing: filing, sidecars, skipping duplicates and deleting. |
| `IPhoneSource.cs` | `--from-iphone`: reading, downloading and deleting on the phone. |

The app runs on Windows only (`net9.0-windows`), because it reads the iPhone through Windows' portable-device interface (the `MediaDevices` package).
| `Utility.cs` | Date reading, file comparison, copying and folder checks. |

## Testing so far

The app was run on small generated sample files: preview, copy, `_D` renaming, sidecar pairing (including `IMG_O` names and `_D` renames), duplicate detection on a second import, and skipping of junk files. `--from-iphone` was tested against a real iPhone with `--older-than 21 --no-delete`:

- 128 files were selected. 50 were downloaded and filed into the right month with their capture dates. 76 couldn't be read from the phone (Explorer fails on them too) and were skipped.
- No mix-ups: no two library files had identical contents under different names, and every file passed the type check.

- Moving with deletion was tested on the 4 oldest files (`--older-than 30`). They were copied into the library and checked. Answering anything other than `yes` deleted nothing. Running again found all 4 as already in the library, and after `yes` exactly those 4 were deleted from the phone and nothing else.
