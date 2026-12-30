# AGENTS.md

Mingent is a Windows desktop app: an AI agent with its own notepad and browser, in C# with no dependencies. These notes are for anyone, human or AI, who changes the code.

## Rules

- The license lets people change Mingent for their own use. Publishing a changed version, selling it, or using its code in another project needs the authors' permission (see `LICENSE`).
- No dependencies. No NuGet, no npm, no downloaded DLLs, no code copied in from elsewhere. If a feature needs a library, write the part you need or leave the feature out. This is the point of the project.
- C# 5 on .NET Framework 4.8. `Build-Mingent.bat` compiles with the csc.exe that ships with Windows, which stops at C# 5: no `$"..."`, `?.`, `nameof`, expression-bodied members, `out var`, tuples or local functions. Write anonymous functions as `delegate (...) { ... }` like the rest of the code.
- A new `.cs` file must be added to `SOURCES` in `Build-Mingent.bat`, or the build will not see it.
- The code has no comments. Keep it that way and make names say what things do.
- Text the user sees is plain and short: sentence case, no exclamation marks, no emoji, and say what happens rather than how clever it is.
- Nothing reaches the internet without going through `Http.Create` or `Net.Check`, so offline mode and the connection list stay true.
- Mingent runs with the invariant culture on every thread (`Program.OneCulture`), so numbers, dates and text comparisons give the same result on every PC. Where the person reads something in their own format (grouped counts, search in their text, the paper size), use `Program.Regional`. A regular expression that ignores case also takes `RegexOptions.CultureInvariant`.
- Start Windows programs by their full path (`Native.WindowsExe`), and refer to framework assemblies in `Build-Mingent.bat` by full path, so a file dropped next to Mingent or in the current folder can't stand in for them. Anything downloaded and run, like the llama.cpp engine, is checked against a SHA-256 first.
- Mingent is portable: everything it keeps lives in the folder Mingent.exe runs from. Its data goes under `Program.DataDir` (`Data`), so "Erase everything" can find it, and the agent's default work folder is `Program.FilesDir` (`Files`). Never write to AppData, LocalLow, %TEMP% or Documents for Mingent's own use. Save paths inside Mingent's folder with `Program.ToStored` and read them with `Program.FromStored`, so a copied folder keeps working. Check `Program.Erased` before writing there. The release zip must never hold a top-level `Data` or `Files` folder.
- An older version installs the next one, so keep the hand-off the same in every version: a copy of the old Mingent.exe runs `--finish-update` with the same arguments, waits for the new version to write `healthy.txt` in the `Data\Updates` folder (30 seconds after it opens, or when it closes normally) and puts the old version back if it closes before that. Before anything is replaced, the old version runs the new build with `--check-release <note>`, which must exit 0 when two of the keys the new build pins signed it and its version matches. Keep these arguments, the `Data\Updates` folder, `result.txt`, `healthy.txt` and the single-instance lock name (`Program.InstanceMutexName`, which includes a hash of Mingent's folder) working, or older versions can't update to it.
- `src/ReleaseKeys.cs` pins the keys that must sign the next release. Keep its layout exactly, the `Pinned` list with one quoted key per line and nothing else, because the updater refuses any other form. Change it only to replace a key, in a release that two of the current keys sign, and never pin fewer than two keys.
- Agent actions that install software, start other programs, delete widely, touch credentials, publish, or click buy and account buttons (except on a page the agent made or changed in the same task) must keep asking the user in Auto mode. See `CommandSafety` in `Shell.cs` and `PermissionCategory` in `AgentCore.cs`.

## Build

Double-click `Build-Mingent.bat`, or run `Build-Mingent.bat /quiet` in a script. It writes `Mingent.exe` next to the .bat and fails on any compiler error. Close Mingent before you build.

## Releasing

1. Commit, then make the release zip from the committed files: everything under a top folder `Mingent/`, named `MinGent-<version>.zip` (for example `MinGent-1.24.0.zip`), with the same version in `src/Program.cs`. Copies before 1.21.0 only accept that spelling; 1.21.0 and later also accept `Mingent-<version>.zip`.
2. On the developer's laptop, build the signer with `src\tools\Build-Signer.bat`. It builds into `%LOCALAPPDATA%\MinGent signer`, outside the repo, so nothing in the repo folder can load into it. Rebuild it only after reading what changed in `src/tools` and `src/Release.cs` since the last build, because it runs with the signing keys. Then run `"%LOCALAPPDATA%\MinGent signer\ReleaseSigner.exe" sign MinGent-<version>.zip tpm:MingentRelease security-key` and touch the YubiKey when Windows asks. This writes `MinGent-<version>.zip.sig.txt` next to the zip.
3. Check it against the keys the previous release pins: `ReleaseSigner.exe verify MinGent-<version>.zip <previous release zip>`.
4. Upload the zip and the `.sig.txt` file to the GitHub release.

The three networks for pictures are not part of a release. They sit in their own GitHub release with the tag `networks`, cut into pieces of 3,600,000 bytes (`subject.onnx.01` and so on), and `Nets.cs` holds their sizes and SHA-256 checksums. A changed network gets a new file name, so older versions keep finding theirs.

The TPM key is named `MinGentRelease`. It lives in that laptop's TPM, under its Windows user, and never leaves the chip. The security key's private key never leaves the YubiKey. There is no password or secret file; `src/ReleaseKeys.cs` holds only the public halves.

## Where things are

| File | What it holds |
| --- | --- |
| `Program.cs` | Start-up, Mingent's folder and its Data and Files folders, single instance, Open with registration |
| `MainForm.cs` | Main window, settings file, Notes tabs and session saving, erase flow |
| `AiPanel.cs`, `MessageBar.cs`, `ChatView.cs`, `Markdown.cs` | Chat pane, message box, how answers are drawn |
| `ChatLook.cs`, `ChatScene.cs`, `PanelScene.cs`, `ChatNames.cs` | How the chat looks, the movements inside it and on the way from the start page to a chat, the names of chats |
| `Motion.cs`, `Stage.cs`, `Sheet.cs` | Movement: the frame clock, curves and scroll bars; pictures that Windows' DirectComposition moves; how windows, menus and small parts come and go |
| `Entrance.cs` | How the main window comes in when Mingent starts |
| `ChatWindows.cs` | Which windows belong to which chat: they hide with it and come back with it |
| `AppShell.cs`, `WindowFrame.cs`, `AppIcons.cs`, `IconMoves.cs`, `SoundView.cs` | The panes of the main window, its frame without a title bar, the icons, how the icon of a running step moves, and the wave of voice mode and dictation |
| `Cat.cs`, `Moods.cs` | The cat: its pixels in two sizes and all icon sizes, its expressions, which one fits what is happening or being said, and how it lives on the start page |
| `Phrases.cs` | Labels next to answers and the lines read aloud, in 19 languages |
| `AskWords.cs`, `CommandFacts.cs`, `Bullets.cs`, `ZoomSign.cs`, `ChatExport.cs` | Permission prompts and questions in the language of the chat; what a command does, in words; lists of points in the memory field; the zoom shown for a moment; a chat saved with all its steps |
| `ChatFiles.cs`, `ModelViewer.cs`, `PictureViewer.cs` | Cards for the files an answer made, pictures kept per message, the 3D viewer, and the picture window with zoom and the original while a button is held |
| `Attachments.cs` | Files and pictures attached to a message: cards, previews, pasting, and the list the agent gets |
| `AgentCore.cs` | Agent loop, system prompt, permission levels, protected paths |
| `SideReply.cs` | The quick answer to a message sent while the agent works: a second request beside the work, and what the work is told about it |
| `AgentTools.cs` | The tools: files, commands, web search and fetch, browser tools |
| `WebTools.cs`, `WebReader.cs` | Web search and pages: opening the best results side by side, the main text, tables and code of a page, and the passages that answer a question |
| `BrowseTool.cs`, `ProgramTool.cs`, `Steps.cs`, `PageTrim.cs`, `NetUse.cs` | The `browser` and `app` tools that take several steps in one call: finding what a step means, waiting until things rest, and telling only what changed; whether a program can go online |
| `MoveFiles.cs`, `ChatLookup.cs`, `PlanBlock.cs` | Moving, renaming and sorting files with undo; looking things up in earlier chats; the checklist that travels inside an answer |
| `AgentAssist.cs` | Repairs tool calls that local models get wrong |
| `AgentHelpers.cs` | Helper agents (explorer, reviewer) |
| `ReviewPlace.cs` | The throw-away copy of the work folder a reviewer works in |
| `AgentExtras.cs` | Memory, desktop program control, secure file erase |
| `Uia.cs`, `WindowShot.cs`, `WinRt.cs` | What is in a window (UI Automation), pictures of windows that fill the screen (Windows.Graphics.Capture), and the parts of Windows reached through WinRT: text recognition, PDF pages, networks |
| `Shell.cs` | Running commands, `CommandSafety`, `TerminalRules` (ssh and read-only server commands) |
| `Terminal.cs` | The agent's own terminal windows: the command line it typed, the check before Enter, ssh detection, reading the terminal's text |
| `Llm.cs` | Model providers: OpenAI-compatible servers, Anthropic, Gemini |
| `Engine.cs` | Built-in llama.cpp engine: pinned release with SHA-256 checksums, opt-in newer releases |
| `ModelLibrary.cs`, `ModelLibraryDialog.cs`, `ModelCatalog.cs` | Local models, Hugging Face search, downloads |
| `Browser.cs`, `BrowserWindows.cs`, `WebView2Interop.cs` | Built-in browser on WebView2 |
| `BrowserScripts.cs` | JavaScript the browser tools run, as C# strings |
| `BrowserConsole.cs`, `ConsoleDrawer.cs` | The browser console: console messages from the DevTools protocol, the check on code the agent runs there, and the console under the page |
| `AdBlock.cs`, `AdRules.cs`, `AdHide.cs`, `AdScripts.cs`, `AdStand.cs` | The ad and tracker blocker of the built-in browser: fetching the public lists, the rules and how a request is judged, what is hidden on a page, the helpers a list may ask for by name, and harmless stand-ins for blocked scripts. Code out of a list is never run |
| `Net.cs`, `Eraser.cs` | Offline mode, connection list, erase everything |
| `Http.cs`, `Json.cs` | HTTP and JSON |
| `Skills.cs` | Skills: the how-tos in the Skills folder, their line in the system prompt, the template for a new one |
| `Schedule.cs` | Scheduled tasks: when a task is due and how they are saved. The runner is in `AiPanel.cs` |
| `Projects.cs` | WorkFolders: each chat's own folder in Files, and which folders can be work folders |
| `Charts.cs`, `Graph.cs`, `GraphPlan.cs`, `GraphPaint.cs`, `GraphCheck.cs`, `GraphFile.cs`, `GraphGuide.cs` | Charts: reading a chart, choosing scales and labels, drawing it in the chat and into files, the check of what it says, its numbers inside the picture, and the guide |
| `Numbers.cs`, `TableLook.cs`, `Chance.cs`, `Forecast.cs` | The `query_data` and `chart` tools, the first look at a table that finds what is wrong with it, tests for real or chance, and forecasts that are tried on the past |
| `BigText.cs` | Text files of any size: an index of their lines, reading parts of them, searching them |
| `Sheet*.cs`, `CellFormat.cs`, `OfficeGuide.cs` | Spreadsheets: working out formulas, number formats, the check for mistakes, the look of new workbooks, drawing sheets, and the viewer |
| `TableOrder.cs` | Sorting tables in answers |
| `OldSharp.cs` | Newer C# in `run_code`, turned into what the compiler of Windows understands |
| `QuickEntry.cs` | The shortcut that brings Mingent up from any program |
| `YouTube.cs` | Video details and transcripts |
| `Video.cs` | Watching videos: moments, time labels and the sheet of pictures. The `watch_video` tool is in `AgentTools.cs` |
| `VideoPlayer.cs` | Playing videos in the chat and in a window with Windows' own media player (`mfplay.dll`), and the still picture of a video |
| `Audio.cs` | Sound files for the agent: reads WAV and AIFF, decodes other formats with Windows Media Foundation, measures loudness, spectrum, pitch and tempo, draws the waveform and spectrogram |
| `AudioDetail.cs`, `AudioFocus.cs` | Deeper sound analysis: hits, beats and bars, notes, sections, lining up two files, and the listening report for sound the agent made |
| `Documents.cs`, `Doc*.cs`, `DocxWriter.cs`, `XlsxWriter.cs`, `PptxWriter.cs`, `Tex*.cs` | Reading and writing documents, formulas. `DocCompare.cs` finds what changed between two versions |
| `PdfText.cs`, `PdfWords.cs`, `PdfFont.cs`, `PdfLayout.cs`, `PdfWriter.cs` | Reading PDFs: text with its places and typefaces; writing plain ones |
| `PdfChange.cs`, `PdfWork.cs`, `PdfMore.cs`, `PdfForms.cs`, `PdfEdit.cs` | Changing PDFs in place: words in the same typeface, signatures, marks, blacking out, fields, locks, pages. `PdfTool` in `WorkspaceTools.cs` is what the agent calls |
| `DesignOffice.cs`, `DeckMaker.cs`, `PaperMaker.cs`, `OfficeScript.cs`, `OfficeFonts.cs` | A designed page becomes a PowerPoint or Word file: the script reads the laid-out page, the two makers write real text, lists, tables, charts, notes and fields, and the typefaces go into the file |
| `PaperGuide.cs` | The guide for documents and the ready parts for paper |
| `OfficePages.cs`, `OfficeView.cs`, `WordView.cs`, `DeckView.cs` | Drawing the pages of Word and PowerPoint files without Office: the file becomes a page for the browser pane, which prints it |
| `PageModels.cs`, `ModelScript.cs` | 3D models on web pages: the viewer that is written beside the page |
| `OfficeEdit.cs`, `OfficeWord.cs`, `OfficeBook.cs`, `OfficeDeck.cs`, `OfficeReview.cs`, `OfficeChart.cs` | The `office` tool: changing existing .docx, .xlsx and .pptx files in place, with tracked changes and comments, and native charts in the files Mingent writes |
| `Workspace.cs`, `Data.cs`, `Stats.cs`, `Images.cs` (loading, saving, colour profiles), `PdfEdit.cs`, `ChartImage.cs`, `WorkspaceTools.cs`, `RunCode.cs` | Tables, statistics, pictures and PDF editing, chart pictures, their tools, and `run_code` with the library its programs get |
| `MathLib.cs`, `Units.cs`, `Symbolic.cs`, `Codes.cs` | Math for programs (matrices, solving, optimisation, calculus, FFT), units, equations, QR codes and barcodes |
| `Geometry.cs`, `Geometry2D.cs`, `Outlines.cs`, `Surface.cs` | 3D models: solids that carry their named parts along, 2D shapes with their offsets, and the boolean engine on closed triangle surfaces |
| `Scad.cs`, `ScadShapes.cs`, `ScadMore.cs`, `ScadForms.cs` | The OpenSCAD-style language, the built-in shapes (BOSL2 names), and threads, screws, gears, sweeps, textures and reliefs |
| `EdgeWork.cs`, `RollingBall.cs`, `Smooth3D.cs` | Rounding and chamfering chosen edges of a finished part, the exact rolling-ball patch for difficult corners, and soft blends from a distance field |
| `Strength.cs`, `Assembly.cs` | The strength check (finite elements on a grid, with finer zooms at the weakest spots), how parts fit, and whether a moving part hits anything |
| `ScadAttach.cs`, `Stock.cs`, `Together.cs` | Parts placed on each other the way BOSL2 does it; boards, sheets and bought parts with their cut lists, plans and outlines; the order of building and its pictures |
| `Render3D.cs`, `ModelShot.cs` | 3D pictures and print checks. The `model_3d` tool is in `WorkspaceTools.cs` |
| `ModelPhoto.cs` | A picture of the finished part on a table or a wall that looks like a photo |
| `StepCad.cs`, `StepCadShapes.cs`, `StepFile.cs` | Makers' CAD files (STEP): reading their parts with their places, and writing a part as one |
| `BambuProject.cs`, `Filaments.cs` | Projects for Bambu Studio with a filament for every part, and the colours filament is sold in |
| `Contacts.cs`, `Drive.cs`, `RoundThings.cs`, `Water.cs`, `NameTags.cs` | Checks of finished models: where parts touch, what turns and drives what, holes and shafts, where water stays; and names in pictures that don't lie on each other |
| `ModelGuide.cs`, `ModelExamples.cs`, `SecondLook.cs` | The design guide and worked examples the agent gets when a design starts, and the second designer (a proposal, then a critique that compares versions) |
| `DesignTool.cs`, `DesignGuide.cs`, `DesignParts.cs` | The `design` tool: plan, pictures, typefaces, ready blocks and the check of pages, sheets, slides, documents and program windows; the guide for each kind; the blocks |
| `PageComposer.cs`, `ComposeScript.cs` | First screens, posters and title slides worked out from a photograph: the script measures the picture and the typeface in the browser pane and lays them out, the composer cuts the subject out, shows the layouts to the second designer and writes the file |
| `PageIcons.cs`, `icons.bin` | The line icons for pages and app menus (Tabler Icons, MIT license): found by name, by what they show and by typical labels in many languages, drawn into a page by the check |
| `AppScreens.cs`, `Signs.cs`, `Tongues.cs` | Screens of web apps and windows of Windows programs from the same script, their symbols, and the words on their buttons: `ComposeScript.Words` has eleven languages, any other is translated once by the model and kept in Data\words |
| `PageCheck.cs`, `PageScript.cs` | Opening a page or sheet at its sizes, measuring it, the pictures of it and the report. `PageScript.cs` holds the scripts that run in the page |
| `PictureSearch.cs`, `WebFonts.cs`, `Cutout.cs` | Pictures from the web; free ones from Wikimedia Commons, the WordPress Photo Directory, Openverse, the Cleveland Museum of Art and NASA with their credits when the user asks for that; typefaces from Google Fonts saved beside a page; freeing the subject of a photograph |
| `ImageTool.cs`, `Studio.cs`, `PhotoGuide.cs` | The `image` tool: what it is called with, one picture, folders, PDFs and icon sets; `Studio` runs the changes in their order and knows every one of them (`Studio.All`); the guide has how retouchers decide and the reference of all changes, so a new change goes into both |
| `Photo.cs`, `Develop.cs`, `Mend.cs`, `Judge.cs` | A picture as linear numbers, light and colour, noise, sharpness, recolouring and matching, and what is measured before anything is touched (cast, tilt, leaning walls, `auto`) |
| `Areas.cs`, `Matte.cs`, `Compose.cs` | Which part a change is for (subject, sky, faces, light, boxes), the fine edge with hair, and putting something on another ground with its shadow, light and blur |
| `Nets.cs`, `Fill.cs`, `Enlarge.cs` | The three networks, fetched in pieces from the release `networks` and checked by their SHA-256, run by Windows.AI.MachineLearning; filling holes; enlarging in tiles |
| `Scan.cs`, `Marks.cs`, `Neat.cs`, `PictureFiles.cs` | Paper in photos, arrows and covered names on screenshots (`Neat` finds the edges of what a frame or a cover is meant for and settles it there), what a photo file tells (EXIF without the place), PDF pages with searchable text, icon sets, WebP |
| `MakePicture.cs` | The `make_picture` tool: picture models through OpenRouter, the price in the question before it, only there with a key |
| `Wording.cs` | The copy editor for the words of finished pieces |
| `MediaTool.cs`, `MediaLook.cs`, `FilmTool.cs` | The `edit_media` tool: what it is called with, looking into recordings (frames, shots, every sentence with its time, loudness, beat), and reading the clips of a film |
| `FilmMake.cs`, `FilmScore.cs`, `FilmVoice.cs`, `FilmCast.cs`, `FilmGuide.cs` | Making a film: cutting by what is said, taking out pauses, pictures over speech, the storyboard and what is measured in it, the mix of speech, music and sounds, the recorded voice and captions; the guide the agent gets for films |
| `Film.cs`, `InsetFeed.cs`, `ComposeScript.cs` | Filming pages picture by picture in the browser pane, with recordings inside them (shared memory of WebView2). The scripts are in `ComposeScript.cs`: `Film` (ready scenes), `Player`, `Clock` (a page's time moved by hand) and `Stage` (what a page gets as `film`) |
| `Material.cs`, `FilmWeb.cs`, `WebShow.cs`, `PageMedia.cs`, `WebStream.cs`, `Mp4Join.cs`, `WebFilm.cs` | Footage from the web: finding videos and pictures, what a page plays, fetching it in pieces and joining them, and recording a player while it plays. The page script comes from `WebFilm.cs` |
| `FlatCheck.cs` | Films and pages of slides are looked at for signs of a generated design |
| `MediaFoundation.cs`, `MediaEdit.cs`, `Scaler.cs`, `Hdr.cs`, `Grade.cs`, `Faces.cs` | Decoding, composing and encoding with Windows Media Foundation, scaling frames on all cores, HDR recordings to ordinary colours, light and colour of recordings, finding faces |
| `FilmEye.cs` | Looks at a film the way a viewer does: where something happens in a recording (so that words keep off it), words that can't be read or are crossed by a line, words over faces, signs of a generated design |
| `FilmFit.cs`, `Gif.cs`, `Mp4Cut.cs` | Small video jobs: MP4 files cut without encoding, a file of at most so many megabytes, GIFs, single pictures, crop and black bars, and when a plain cut leaves size and sound alone |
| `FilmPhotos.cs` | Photographs for films from a few plain words: searches, has the best one picked from a contact sheet and saves it |
| `FilmBeside.cs`, `FilmTouch.cs`, `FilmScreen.cs`, `MediaShift.cs` | What a clip can be given besides its cut: two recordings at once, a second camera or a separate microphone lined up by the sound, a logo, a timelapse; hiding faces and places with a blur that follows them, steadying, following a person; green screens; the time shifts written in mp4 files, which Windows passes over |
| `Retouch.cs` | The picture tool inside videos: light and colour worked out on a few frames and laid over all of them as one table, noise taken out between frames, and `Patch`, which puts what was behind a removed thing into every frame, fitted to a moving camera and behind whatever passes in front |
| `Heard.cs`, `WordTimes.cs`, `FilmSound.cs`, `VoiceClean.cs` | What is said in a recording and when, to a few hundredths of a second for every word, loudness, tempo and changing speed without changing pitch, taking noise out of speech |
| `FilmSounds.cs`, `SoundSearch.cs`, `sounds.bin` | Recorded sounds that come with Mingent (Kenney, CC0), the index of free recordings on Freesound and free music on archive.org, and the search in it |
| `NumberWords.cs` | Figures written out in 19 languages, for voices that can't read them |
| `LocalVoice.cs` | The voice that runs on the user's PC (LFM3-Audio): asking it, and hearing when it falls into a loop |
| `Dictation.cs`, `ReadAloud.cs`, `HandsFree.cs`, `SpokenWords.cs`, `Pace.cs` | Dictation, reading replies aloud, and hands-free talking with the echo-free microphone; fillers and spoken orders; the speed of a voice without changing its pitch |
| `SpeechDetector.cs`, `voice/` | Tells speech from noise: the network's math in C#, its trained numbers (Silero VAD) and their license |
| `EditorView.cs`, `Document.cs`, `TabStrip.cs`, `FindBar.cs`, `Syntax.cs` | Notes editor |
| `SettingsDialog.cs`, `ScheduleWindow.cs`, `Sidebar.cs`, `Controls.cs`, `UiKit.cs`, `Theme.cs`, `AppHighlight.cs` | Settings, chat list, controls, theme |
| `Secret.cs` | API keys encrypted with Windows DPAPI |
| `Updater.cs`, `UpdateWindow.cs`, `Release.cs`, `ReleaseKeys.cs` | Updates: the release signature note and two of the pinned keys, download and build in a staging folder, then a copy of the running version replaces the files in place after Mingent closes |
| `tools/ReleaseSigner.cs` | The developer's signing tool: a TPM key, and a security key through Windows WebAuthn |
