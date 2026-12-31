@echo off
setlocal EnableExtensions DisableDelayedExpansion
title Mingent - build
cd /d "%~dp0"

set "QUIET="
if /i "%~1"=="/quiet" set "QUIET=1"

echo.
echo  ==============================================================
echo    Mingent builder
echo    Compiles the source code in the "src" folder into Mingent.exe
echo    using the C# compiler that is already part of Windows
echo    (.NET Framework 4). Nothing is downloaded or installed.
echo  ==============================================================
echo.

set "CSC="
for %%D in (Framework64 Framework) do (
    if not defined CSC if exist "%WINDIR%\Microsoft.NET\%%D\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\%%D\v4.0.30319\csc.exe"
)
if not defined CSC (
    echo  [X] The C# compiler of the .NET Framework 4 was not found.
    echo      It is built into Windows 10 and Windows 11. On older Windows,
    echo      install ".NET Framework 4.8" from Microsoft and run this again.
    goto :failed
)
for %%I in ("%CSC%") do set "NET=%%~dpI"
set "SYS=%WINDIR%\System32"

set "SOURCES=Program.cs Theme.cs Syntax.cs Document.cs EditorView.cs TabStrip.cs FindBar.cs MainForm.cs UiKit.cs Motion.cs AppShell.cs WindowFrame.cs Sheet.cs Stage.cs Entrance.cs AppIcons.cs IconMoves.cs Json.cs Net.cs Eraser.cs Http.cs Secret.cs Llm.cs Hosts.cs RouterSignIn.cs ModelCatalog.cs ModelLibrary.cs Engine.cs Shell.cs CommandFacts.cs AgentCore.cs AgentTools.cs SearchText.cs AgentAssist.cs AgentExtras.cs Uia.cs AgentHelpers.cs Skills.cs Charts.cs TableOrder.cs PlanBlock.cs OldSharp.cs WebReader.cs PageManners.cs WebPrices.cs WebNear.cs WebTools.cs Steps.cs BrowseTool.cs PageTrim.cs ProgramTool.cs NetUse.cs Graph.cs GraphPlan.cs GraphPaint.cs GraphCheck.cs GraphFile.cs Workspace.cs Data.cs TableLook.cs Stats.cs Chance.cs Forecast.cs MathLib.cs Units.cs Symbolic.cs Codes.cs ChartImage.cs WinRt.cs Images.cs Photo.cs Develop.cs Matte.cs Nets.cs Areas.cs AskWords.cs Fill.cs Compose.cs Enlarge.cs Judge.cs Mend.cs Scan.cs Marks.cs Neat.cs Studio.cs Cutout.cs PdfEdit.cs PdfChange.cs PdfWords.cs PdfWork.cs PdfMore.cs PdfForms.cs DocCompare.cs OfficeView.cs WordView.cs DeckView.cs OfficePages.cs OfficeReview.cs Geometry.cs Geometry2D.cs Outlines.cs Scad.cs ScadMore.cs ScadAttach.cs MoveFiles.cs ReviewPlace.cs ChatLookup.cs SpokenWords.cs Pace.cs ScadForms.cs Surface.cs ShapeShelf.cs EdgeWork.cs ScadShapes.cs Smooth3D.cs RollingBall.cs Strength.cs Assembly.cs Filaments.cs BambuProject.cs Water.cs RoundThings.cs Contacts.cs Together.cs Stock.cs StepFile.cs StepCad.cs StepCadShapes.cs Render3D.cs ModelPhoto.cs ModelShot.cs RunCode.cs ModelGuide.cs ModelExamples.cs WorkspaceTools.cs Numbers.cs GraphGuide.cs ImageTool.cs PictureFiles.cs PhotoGuide.cs MakePicture.cs Schedule.cs ScheduleWindow.cs Projects.cs Video.cs VideoPlayer.cs QuickEntry.cs YouTube.cs Audio.cs AudioDetail.cs AudioFocus.cs BigText.cs Dictation.cs SpeechDetector.cs Signs.cs HandsFree.cs MediaFoundation.cs MediaEdit.cs Scaler.cs Hdr.cs Gif.cs Mp4Cut.cs MediaTool.cs MediaLook.cs Film.cs FilmSound.cs FilmVoice.cs FilmCast.cs FilmTouch.cs FilmWeb.cs Material.cs PageMedia.cs WebStream.cs Mp4Join.cs WebFilm.cs WindowShot.cs Bullets.cs Drive.cs NameTags.cs AdRules.cs AdHide.cs AdScripts.cs AdStand.cs AdBlock.cs ChatExport.cs SideReply.cs ZoomSign.cs WebShow.cs Retouch.cs MediaShift.cs FilmScreen.cs FilmBeside.cs FilmTool.cs FilmFit.cs FilmGuide.cs FilmEye.cs FilmPhotos.cs FilmMake.cs FilmScore.cs InsetFeed.cs Heard.cs WordTimes.cs Grade.cs Faces.cs SoundSearch.cs FilmSounds.cs VoiceClean.cs Phrases.cs ReadAloud.cs NumberWords.cs LocalVoice.cs Release.cs ReleaseKeys.cs Updater.cs UpdateWindow.cs Markdown.cs TexParse.cs TexLayout.cs Documents.cs PdfText.cs DocBuild.cs DocExport.cs DocxWriter.cs XlsxWriter.cs CellFormat.cs SheetCalc.cs SheetSpill.cs SheetWork.cs SheetMore.cs SheetFile.cs SheetCheck.cs PptxWriter.cs OfficeChart.cs OfficeFonts.cs DeckMaker.cs PaperMaker.cs OfficeScript.cs DesignOffice.cs OfficeEdit.cs OfficeGuide.cs OfficeWord.cs OfficeDeck.cs OfficeBook.cs SheetStyle.cs SheetMaker.cs SheetLook.cs SheetPaint.cs SheetViewer.cs SheetShots.cs PdfFont.cs PdfLayout.cs PdfWriter.cs AppHighlight.cs ChatView.cs ChatLook.cs ChatScene.cs PanelScene.cs ChatFiles.cs ChatNames.cs ModelViewer.cs PictureViewer.cs ChatWindows.cs AiPanel.cs MessageBar.cs SoundView.cs Attachments.cs Terminal.cs Browser.cs BrowserWindows.cs BrowserScripts.cs BrowserConsole.cs DesignGuide.cs DesignParts.cs PaperGuide.cs PageIcons.cs PageModels.cs ModelScript.cs WebFonts.cs Wording.cs PictureSearch.cs SecondLook.cs PageScript.cs PageCheck.cs FlatCheck.cs ComposeScript.cs Tongues.cs PageComposer.cs AppScreens.cs DesignTool.cs ConsoleDrawer.cs WebView2Interop.cs SettingsDialog.cs ModelLibraryDialog.cs Controls.cs Sidebar.cs Cat.cs Moods.cs"
for %%F in (%SOURCES% Mingent.manifest Mingent.ico voice\speech-detector.bin signs.bin icons.bin sounds.bin) do (
    if not exist "src\%%F" (
        echo  [X] Missing file: src\%%F
        echo      Keep this .bat file next to the "src" folder - extract the whole folder first.
        goto :failed
    )
)
set "LIST=%TEMP%\Mingent-build-%RANDOM%%RANDOM%.txt"
>"%LIST%" (for %%S in (%SOURCES%) do @echo src\%%S)
if not exist "%LIST%" (
    echo  [X] The list of source files could not be written to %TEMP%.
    goto :failed
)

if not exist "Mingent.exe" goto :notrunning
:checkrunning
2>nul (>>"Mingent.exe" echo off) && goto :notrunning
if defined QUIET (
    echo  [X] Mingent is running from this folder. Close it and build again.
    goto :failed
)
echo  [!] Mingent is running from this folder. Close it, then press any key to continue...
pause >nul
goto :checkrunning

:notrunning
set "ICONARGS=/win32icon:src\Mingent.ico"
set "HELPERARGS=/resource:src\signs.bin,design.signs /resource:src\icons.bin,design.icons /resource:src\sounds.bin,film.sounds /resource:src\voice\speech-detector.bin,voice.speech-detector"
set "WINRT="
set "WINML="
if exist "%SYS%\WinMetadata\Windows.Foundation.winmd" if exist "%NET%System.Runtime.WindowsRuntime.dll" if exist "%NET%System.Runtime.dll" (
    set "WINRT=/define:WINRT /r:"%NET%System.Runtime.dll" /r:"%NET%System.Runtime.WindowsRuntime.dll" /r:"%NET%System.Runtime.InteropServices.WindowsRuntime.dll" /r:"%NET%System.Threading.Tasks.dll""
    for %%M in ("%SYS%\WinMetadata\*.winmd") do call set "WINRT=%%WINRT%% /r:"%%~fM""
    if exist "%SYS%\WinMetadata\Windows.AI.winmd" set "WINML=/define:WINML"
)
echo  Compiler: %CSC%
echo  Building Mingent.exe ...
echo.

:compile
"%CSC%" /nologo /noconfig /target:winexe /optimize+ /platform:anycpu /warn:0 /codepage:65001 /out:Mingent.exe /win32manifest:src\Mingent.manifest %ICONARGS% %HELPERARGS% /r:"%NET%System.dll" /r:"%NET%System.Core.dll" /r:"%NET%System.Drawing.dll" /r:"%NET%System.Windows.Forms.dll" /r:"%NET%System.Security.dll" /r:"%NET%System.IO.Compression.dll" /r:"%NET%System.IO.Compression.FileSystem.dll" /r:"%NET%System.Xml.dll" /r:"%NET%Accessibility.dll" /r:"%NET%System.Numerics.dll" %WINRT% %WINML% @"%LIST%"
set "RESULT=%errorlevel%"
if not "%RESULT%"=="0" if defined WINML (
    set "WINML="
    goto :compile
)
if not "%RESULT%"=="0" if defined WINRT (
    echo.
    echo  Building again without the Windows 10 parts ^(PDF pages, text recognition, more image formats^) ...
    echo.
    set "WINRT="
    goto :compile
)
if not "%RESULT%"=="0" goto :failed
if not exist "Mingent.exe" goto :failed
del "%LIST%" >nul 2>nul

echo.
echo  ==============================================================
echo    Done. Mingent.exe was created here:
echo    "%~dp0Mingent.exe"
echo.
echo    README.txt explains how to pick a model and get started.
echo  ==============================================================
echo.
if defined QUIET goto :end
"%SYS%\choice.exe" /C YN /N /M "  Start Mingent now? [Y/N] "
if errorlevel 2 goto :end
start "" "%~dp0Mingent.exe"
goto :end

:failed
if defined LIST del "%LIST%" >nul 2>nul
echo.
echo  Build FAILED - see the messages above.
echo.
if not defined QUIET pause
endlocal
exit /b 1

:end
endlocal
exit /b 0
