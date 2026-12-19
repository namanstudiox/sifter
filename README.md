# Sifter

Sifter is a Windows desktop app for sorting photos one swipe at a time. Choose your folders, swipe right to keep a photo, or swipe left to send it to the Recycle Bin. Your photos and preferences stay on your PC.

![Sifter showing a road trip photo](docs/sifter.png)

## Download

[Download Sifter.exe](https://github.com/namanstudiox/sifter/releases/latest/download/Sifter.exe) and open it on 64-bit Windows. The standalone executable includes the .NET runtime.

## Run from source

Install the .NET 8 SDK on Windows, then run:

    dotnet run --project Sifter.csproj

## Choose folders

Open **Folders** or start Sifter for the first time. The checklist searches common personal locations including Pictures, Desktop, Documents, Downloads and local OneDrive folders. Discovery checks names and attributes without opening photos. Counts include previously kept images. Filter by location in the sidebar or search by folder name or path. The Selected view shows checked folders. Tick the folders you want and click **Start sorting**. Sifter starts with no locations selected. Only files directly in saved folders enter the deck. Add each subfolder separately. Sifter remembers your selection in %LOCALAPPDATA%\Sifter\folders.json.

Use **Add folders** for missing locations. Untick a folder to remove it. Removing the last one and clicking **Clear selection** stops scanning. This leaves the photos and kept history in place. Saving starts a fresh round and ends the previous undo session. Cancel returns to the current round.

Sifter skips common project folders, graphics assets, hidden files, links, junctions and online-only files. Some synced folders may be skipped as Windows reparse points. It checks eligibility again before recycling. Review each photo and its path before swiping. OneDrive can sync changes in folders it manages.

## Appearance and controls

The grid and list buttons switch folder layouts without changing your picks. Album covers are generated from folder names and paths. Hover for the full path. The sun or moon switches themes and saves the preference on this PC. Hold Space while reviewing a photo to see it without the controls and check its full folder path. Release Space to return without recording a choice. F11 toggles full screen. Escape exits full screen.

The bottom toolbar shows the file details, sorting controls and totals. Hover over the date to see the complete folder path. The folder button reopens the picker. A choice is committed when the card leaves the screen. Only eligible files inside selected folders are previewed, including the next card loaded in advance.

## Sorting

- Drag right, click Keep or press Right to keep a photo in its current folder.
- Drag left, click Delete or press Left to move a photo to the Windows Recycle Bin. Only local fixed drives are supported for recycling.
- Release a short drag to spring back. Press Z or click Undo to reverse the last choice, including on the summary screen. Restoring requires the item to remain in the bin and its original name to be available.
- The counter shows the current position and deck size. The summary lists keeps, deletions and any unreadable files. View deleted opens the full Windows Recycle Bin. Start again replays files still present from this deck. Reopen the app to scan for new files.

Sifter remembers keeps in %LOCALAPPDATA%\Sifter\kept.json by path, size and modification time. Undo is limited to the current round. The displayed date is the modification date.

JPG, JPEG, PNG, BMP, GIF, WebP and HEIC are scanned. Preview uses Windows image codecs. WebP and HEIC may require the corresponding Windows image extensions. Animated files show a still frame.

## Build and test

With the .NET 8 SDK on Windows, run `dotnet build -c Release` from the project folder. To create a distributable build, run `dotnet publish Sifter.csproj -c Release -o artifacts/Sifter`. Open `artifacts/Sifter/Sifter.exe` on a PC with the .NET 8 Desktop Runtime. Keep the published files together.

For the automated test, run the following in PowerShell with two readable photos.

    .\artifacts\Sifter\Sifter.exe --smoke "C:\photos\one.jpg" "C:\photos\two.jpg" | Out-Null
    Get-Content smoke.log -Tail 22

The test copies both inputs into a unique temporary directory, uses isolated history, exercises short and full swipes, checks persistence and totals, and compares the restored copy byte for byte. It leaves the copies in place.
