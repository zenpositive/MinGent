Mingent
=======
An AI agent for Windows that works with models on your own PC. Tell it what
you want done and it reads and changes your files, runs commands, searches
the web and uses its own built-in browser, showing every step as it works.
It has its own notepad for your notes and for the files it works on.

It runs models on your PC with its built-in engine, or Claude, Gemini,
OpenAI or OpenRouter models with your own API key. It controls only the
programs it starts itself, and a program you opened only if you allow that
one program. While it uses one, it moves your mouse pointer and types into
that window. Before each step it waits until you have left the mouse and
keyboard alone for a second (four seconds at most), but it's still best to
leave them alone until it is done.

No dependency tree: no installer, no packages, no plugins and no automatic
updates.
Portable: everything Mingent keeps, from chats and settings to the files it
works on and downloaded models, stays in its own folder. Copy the folder to
move Mingent; delete it to remove it.
Mingent itself has no third-party code. You compile it yourself from the
source in the "src" folder with the C# compiler that is part of Windows, so
the program you run is the code you can read. Four small data files come from
elsewhere: the trained numbers Mingent uses to tell speech from noise (Silero
VAD, MIT license, in src\voice), the outlines of the symbols the design tool
gives to apps and programs (Phosphor Icons, MIT license, src\signs.bin), the
icons it draws inside pages (Tabler Icons, MIT license, src\icons.bin) and
recorded sounds for films with a list of more to find (src\sounds.bin: sounds
by Kenney, public domain; the labels of the list are from FSD50K by Fonseca,
Favory, Pons, Font and Serra, CC BY 4.0).
Three trained networks for pictures (101 MB together) are not in the download.
Mingent fetches each one from its own GitHub page the first time a picture
needs it, compares it with the checksum in the source, and runs it with the
part of Windows made for that. They are IS-Net (cutting out, Apache 2.0
license), LaMa (filling in, Apache 2.0) and Real-ESRGAN (enlarging, BSD
license); see src\networks-license.txt.
The optional built-in engine is llama.cpp's prebuilt server (with NVIDIA's CUDA
runtime on NVIDIA cards), downloaded with your first model, and the built-in
browser is Microsoft Edge WebView2.

This is version 2.4.0. Report problems at
https://github.com/zenpositive/Mingent/issues.

Mingent is free to use, at home and at work, and comes with no warranty. Read
LICENSE AND YOUR OWN RISK at the end of this file before you let it work on
anything you care about.


BUILD IT (one time, takes a few seconds)
----------------------------------------
1. Extract the whole Mingent folder into your own user folder, for example
   Documents\Mingent. Mingent keeps everything in this folder, so it needs a
   folder it can write to (not Program Files).
2. Double-click  Build-Mingent.bat
3. Mingent.exe appears next to the .bat file. That one file is the whole app.

The exe is compiled on your own PC from the readable source code in the "src"
folder, using the C# compiler that is already part of Windows 10/11
(.NET Framework 4.8). Nothing is downloaded or installed.

If Windows says "Windows protected your PC" when you start the .bat (it does
that for files that came from the internet): click "More info" > "Run anyway",
or right-click the .bat > Properties > tick "Unblock" > OK.

Smart App Control (Windows 11) or a company's application control policy can
block new, unsigned programs - a freshly built Mingent.exe or the built-in
engine (llama-server.exe). Windows then says the app was blocked (sometimes as
"your organization's Device Guard policy"). There is no exception for single
programs, and Mingent does not try to get around it. If only the engine is
blocked, cloud models still work.

To rebuild after changing the code, close Mingent and run the .bat again.
"Build-Mingent.bat /quiet" builds without any questions (for scripts).


SUPPLY CHAIN
------------
Most AI tools pull in hundreds of packages from npm or PyPI and update
themselves. Each of those is a way in: a hijacked maintainer account or a
look-alike package runs its code on your PC, next to your files, keys and
sign-ins. Mingent has none of that.
- No packages. It uses only the .NET Framework that comes with Windows. All
  of it is in "src": about 231,000 lines of C# you can read.
- No prebuilt programs. A release is the source code and Build-Mingent.bat,
  which compiles it with csc.exe from Windows itself.
- No automatic updates, plugins, extensions or telemetry. A new version
  arrives only when you download and build it, or when you click Update now:
  Mingent looks for a newer signed release when it starts and twice a day
  while it runs, and shows "Update to ..." in the chat list; "Check for
  updates" in Settings > General does the same on demand. "Look for updates
  when Mingent starts" there turns the automatic look off.
- "Check for updates" installs a release only if both release keys pinned
  in your version signed it: one locked in the TPM chip of the developer's
  PC, and a security key that has to be touched for each signature. One key
  alone can't sign a release. Mingent checks the download against the
  SHA-256 in the signature and builds it from source with the C# compiler
  in Windows. Then it closes, puts the new version in place of the old one
  in the same folder, and opens again, so shortcuts and pins keep working.
  If the new version fails to start, the old one is put back. A release
  without both signatures is never installed.
- The one program Mingent downloads, the built-in engine (llama.cpp's
  server), is pinned to one release and checked against SHA-256 checksums
  written in the source before it is unpacked. Models are checked against the
  SHA-256 checksum Hugging Face lists for each file, when it lists one.
- Newer llama.cpp releases are offered as well and installed only when you
  click Update now. They are checked against the checksums GitHub lists for
  them, which protects the download but can't vouch for the release itself.
- The agent asks before it installs software (pip, npm, winget and the
  rest), also in Auto mode, unless you switch that off in Settings > Safety.
  Full auto asks nothing. The check reads the command; it can't see what a
  script does once it runs.
To check a download, compare its SHA-256 with the one on the release page.
In PowerShell: Get-FileHash .\MinGent-2.4.0.zip


THE WINDOW
----------
- Left: your chats, grouped by Today, Yesterday, Previous 7 days and so on,
  with a search box (it finds chats by their titles and by what you and the
  agent wrote in them, and a chat you open from it shows where the words
  come up), New chat, Models (the model library) and Settings. The button at
  the top hides the list. In a narrow window it is hidden by itself and opens
  on top of the chat.
- Each chat's "..." button has Rename, Archive and Delete. Archived chats
  leave the list but stay on your PC; "Archived chats" at the bottom of the
  list shows them, and opening one moves it back. Deleting a chat deletes
  its own folder in Files too (see Workspace). "Delete all chats" in
  Settings > Privacy deletes archived chats too.
- Several chats can work at once. When you open another chat or start a new
  one while the agent works, the first chat keeps working in the background,
  and there is no limit to how many do. In the list a working chat has a green dot, one
  that waits for your OK or an answer an amber one, and one that has finished
  while you were elsewhere a blue one. Each chat has its own
  browser. With a model on this PC (the built-in engine, LM Studio or your
  own server here) the chats take turns, one whole task at a time, since one
  model serves them all; with a cloud model they work side by side. Only one
  chat at a time uses the mouse and keyboard in a program. A temporary chat
  can't work in the background, since it isn't in the list.
- Middle: the chat and the message box.
- Right, when you or the agent need them: Notes (a full text editor with tabs;
  each chat keeps its own) and the browser. The two buttons at the top right
  of the chat show or hide them; drag the gaps between the panes to resize
  them.
- The x at the top right of the chat closes the agent and its chat list, so
  Mingent works as a plain notepad. The face button above Notes, or
  Ctrl+Shift+A, brings it back; it also comes back by itself when it needs
  your OK. Mingent remembers which way you left it.


CHATS
-----
- Type what you want and press Enter - a question, "fix the crash when the
  input is empty", "make a small website in a folder called site on my Desktop
  and show it in the browser", "find the newest version of X and update
  package.json". Shift+Enter starts a new line.
- While it works, one line under your message shows its face and what it is
  doing right now, in plain words. The agent writes a few words for each
  step ("Checking how the parser reads dates"), and next to them Mingent
  shows the step that runs ("Reading parser.py", "Running dotnet test") or
  the item of the checklist it is on. It never just says "Thinking" or
  "Working"; the thought itself is inside the steps. The window's title
  says the same.
  Text shows in the chat only once it will stay there. Short notes the
  agent writes on the way stay inside the steps, and so does an answer that
  Mingent is about to send back for testing or for a review, so nothing
  shows up and then goes away.
  Click the line to open every step: its thoughts, the files it read, the
  exact lines it changed, the commands it ran and their output. When it is
  done the line sums it up ("Read 2 files, edited parser.py, ran 1 command
  - 1m 14s").
- Charts: when numbers are easier to see than to read, the agent puts a chart
  into its answer ("chart the monthly totals from sales.csv"). Point at it to
  read the values. The buttons on it switch between the chart and its table,
  and copy it as a picture or its numbers as a table that pastes into Excel,
  Word or Google Sheets. A picture of a chart that is saved carries its numbers
  inside, so the agent can change it later. Mingent draws charts itself;
  nothing is downloaded for them.
- Tables in an answer can be sorted: click the heading of a column.
- You can keep typing while it works. Messages you send then wait at the
  bottom of the chat and the agent reads them at its next step, so you can add
  details or change direction without stopping it. When it reads one, the
  steps it took before fold away above your message, and what it says back
  shows under it in the open. A question it answers right away, and then goes on
  with its work. Until it reads one, a waiting message has a
  pencil to edit it and a bin to remove it (Up in the empty message box edits
  the last one). While you edit, the agent keeps working but doesn't read that
  message, or the ones after it, until you save. If it finishes in the
  meantime, the message goes out when you save. Stop puts queued messages back
  in the message box.
- "Send now" on a waiting message doesn't wait for the next step: it stops
  what the agent is doing at once (its reply, or the tool that is running)
  and hands it your message right away. The agent is told what was cut
  short, so it can check a step that may have done only part of its work.
- When the agent asks you something, the question card lists its suggested
  answers, the one it recommends first; the last row of the card takes an
  answer of your own. It can ask up to four questions in a row, and gets the
  answers together. When it
  offers a plan, type there what to change.
- Select any text in the chat with the mouse and copy it (Ctrl+C), or use the
  Copy button under an answer or a code block. Right-click for "Copy the whole
  conversation", or on an answer with a table for "Copy the table", which
  pastes into Excel, Word or Google Sheets as a table. Error messages and
  notices can be selected and copied too,
  and error dialogs have a Copy button.
- "Save it with all steps" in the three dots at the top right writes the whole
  chat into a file: what you wrote, the answers, and every step with what went
  in and what came out. Passwords and keys are left out of it.
- Bigger jobs get a plan, shown as a checklist above the message box. While
  the agent works, the step it is on shows next to its status; click the
  checklist to fold it away or open it again.
- Plans: when a job is big or could go wrong, or when you ask for a plan, the
  agent only reads and researches first, then shows you its plan as a card.
  "Start" goes ahead, "Start in Auto" goes ahead without asking about
  ordinary steps, and "Keep planning" lets you change the plan. Nothing is
  changed before you approve it. In Full auto it shows you the plan and starts
  by itself; the plan stays in view while it works.
- Earlier chats: ask about something from before ("where did you put the
  birdhouse files?", "what did we decide about the prices?") and the agent
  looks it up in your other chats, also in archived ones. This is part of
  Memory in the settings. What was said with a model on this PC is not shown
  to a cloud model.
- Attach files, folders and pictures with +, by dropping them anywhere on the
  chat, or with Ctrl+V (a screenshot, a picture copied from a browser, files
  copied in Explorer). They show as cards above the message box, pictures as
  small previews; the x on a card removes it. Dropped on Notes, text files
  open there and anything else (a PDF, a picture, a folder) is attached to the
  chat. In the chat, click a picture to see it larger, a text file to open it
  in Notes, a document to open it, and anything else to show it in its folder.
  The agent gets the full path of each one, and models that can see pictures
  get the pictures too.
- Documents: attach a PDF, Word, Excel, PowerPoint, OpenDocument, RTF or EPUB
  file with + (or name it in your message) and the agent reads its text -
  PDFs page by page, spreadsheets as tables, slides with their speaker notes.
  It reads such files from a web link too, and scanned PDFs with the text
  recognition of Windows.
- Sound files: attach or name a WAV, MP3, M4A, FLAC, WMA or other sound file,
  or a video, and the agent measures its sound: loudness, peaks and clipping,
  silences and background noise, stereo, frequency balance, the strongest
  tones, pitch, tempo and a rough key. Models that can see images also get a
  waveform and a spectrogram. What is said in a recording it writes down with
  the time of every sentence (see Video and sound). It can't name a song. Mingent
  reads WAV and AIFF itself and other formats with the decoders built into
  Windows. When it needs more, the agent asks for one thing at a time: the
  beat and bar times, the hits (kick, snare, hi-hat), the notes of a melody,
  the sections of a song, or where a second file lines up with the first
  (to the sample when they share audio, and whether they drift apart). For
  a sound it made in code, it can listen to it: how it starts and ends,
  clicks between notes, pitch and tuning, tone and aliasing, clipping and
  DC offset. Long lists go to a .csv file in the workspace instead of the
  chat.
- It also makes Word, Excel, PowerPoint and PDF files: ask for "a Word report",
  "slides about ..." or "a spreadsheet of ..." and it writes the file, with
  headings, tables, pictures, formulas and links. What people will look at goes
  through the design tool (see Documents below). Excel files get real numbers
  and dates; formulas that could reach the internet or other files stay plain
  text. Open the result with the Open link in the chat. The agent uses this
  instead of installing Python libraries or other programs, and it uses a tool
  you name.
- Scripts: the agent uses what is already on your PC. Python only if it is
  installed; otherwise PowerShell for small jobs and C#, compiled with the
  compiler that comes with Windows, for heavy work such as generating sound.
  It doesn't install a language just for one task.
- Math: formulas the model writes in LaTeX are typeset - $...$ or \(...\)
  inside a sentence, $$...$$ or \[...\] on their own lines. Selecting a formula
  copies it as plain text with real symbols; "Copy" under the answer copies
  the LaTeX.
- If a reply stops because of an error, "Continue" picks up where it stopped.
- A chat's "..." button, or a right-click, renames, archives or deletes it
  (F2 and Delete work too). Deleting really deletes: the chat file is
  overwritten before it is removed, and what the agent remembered in that
  chat is forgotten too. It can't be undone, so Mingent asks first. Older
  saves of a chat are overwritten as well each time it is saved.
- The ring under the message box shows how full the model's context window is
  (amber at 70%, red at 90%). Long chats are summarized automatically when
  they get close to the limit; click the ring and "Compact now", or type
  /compact, to do it sooner. Your latest message is always kept as it is, and
  your earlier messages are kept word for word next to the summary, as many
  as fit. When one long task fills the context, its first steps are
  summarized and the latest ones kept, so the agent can go on. The summary
  is written from the whole chat; your messages, your answers to the agent's
  questions, the plan you approved and what helpers found come first when it
  doesn't all fit, and the checklist carries over. The summarized part stays
  with the chat, and the agent can search it when it needs an exact detail,
  such as an error message.
  The 200 most recent chats are kept; archived chats are kept until you delete
  them.
- Commands: type / in the message box and a list of them pops up - /compact,
  /new (or /clear) for a new chat, /temp for a temporary chat, /skill to write
  a new skill, /schedule to set up a task that runs by itself.
  Your skills are in the same list (see Workspace). Pick one with the arrow
  keys and Enter or Tab, or click it.
- Temporary chat: the dashed bubble at the top right of a new chat. It is not
  saved to your chats and memory stays off. It's gone as soon as you leave it
  (a new chat, another chat from the list, or closing Mingent), and the
  built-in browser's history is cleared then (after a crash, the next time
  Mingent starts); sign-ins stay. Click the bubble and "Keep this chat" to
  save it after all.


KEYBOARD
--------
  (the same list is in the app: ... at the top right > Keyboard shortcuts)

  Ctrl+Shift+N         new chat
  Ctrl+Shift+A         jump to the message box (opens the agent if closed)
  Ctrl+Alt+Space       from any program: bring Mingent to the front with the
                       message box ready (off until you choose it, see below)
  Enter / Shift+Enter  send / new line
  Esc                  stop the agent (in the chat or the message box)
  /                    in the message box: list the commands and skills
  Ctrl+Shift+E         show / hide Notes
  Ctrl+Shift+B         show / hide the browser
  Ctrl+,               settings
  Ctrl +  -  0         zoom the chat or Notes in / out / back (whichever has
                       the keyboard focus; Ctrl + mouse wheel works too)
  Ctrl+C / Ctrl+A      in the chat: copy the selection / select everything

  Notes:
  Ctrl+N or Ctrl+T     new tab              Ctrl+F           find
  Ctrl+O               open                 Ctrl+H           replace
  Ctrl+S               save                 F3 / Shift+F3    next / previous match
  Ctrl+Shift+S         save as              Ctrl+G           go to line
  Ctrl+W or Ctrl+F4    close tab            Alt+Z            word wrap on/off
  Ctrl+Tab             next tab             Ctrl+Z / Ctrl+Y  undo / redo
  Ctrl+Shift+Tab       previous tab         Alt+Left/Right   back / forward

  Browser:  Ctrl+L, F6 or Alt+D go to the address bar. Ctrl+Shift+J shows
            or hides the console, F12 opens the developer tools.
  Models:   Up / Down choose, Enter opens, uses or downloads the selected
            model; the menu key or Shift+F10 lists all you can do with it.

  While a web page in the browser has the keyboard focus, Ctrl+Shift+N, A, E
  and B, Ctrl+, and Ctrl+N, T, O, S, Shift+S and Ctrl+Tab still work; other
  keys go to the page. In Notes, Ctrl+C / Ctrl+X with nothing selected copies
  / cuts the whole line, and double-click selects a word, triple-click a line.

  From any program: Settings > General > Keyboard shortcuts has "Bring up
  Mingent from any program". Choose Ctrl+Alt+Space, Alt+Shift+Space or
  Ctrl+Alt+Enter there, and that shortcut brings Mingent to the front with
  the message box ready, whatever program you are in. It is off until you
  choose one and works while Mingent is running, also when it is minimized.
  Windows gives a shortcut to one program at a time: when another program
  already has the one you chose, Mingent tells you so when you save.


MODELS
------
The model menu is at the bottom right of the message box; each time you open
it, Mingent checks again which models are there and updates the list while
it is open. If you have not picked one, Mingent uses the first that works: a
model in the built-in engine, then LM Studio, then Claude, then OpenAI, then
Gemini, then OpenRouter. When a provider has more models than fit on the
screen, the menu shows the first few (and the one you use) plus "All N
models..." for the full list.

- Built-in engine: runs GGUF models on this PC with llama.cpp b13145. It comes
  with the first model you download under Models in the sidebar. Mingent picks
  the right build for your graphics card (NVIDIA CUDA, Vulkan or CPU; the CPU
  build for NVIDIA cards with less than about 3.5 GB of memory, where the
  processor is faster). It also finds GGUF models LM Studio already
  downloaded, so you do not need two copies. The "Engine" button at the top of
  the model library switches to another build or removes the engine. With
  two or more graphics cards, the engine spreads a model over all of them by
  itself (the CUDA builds use the NVIDIA cards, Vulkan every card except
  graphics built into the processor), and the model library adds up their
  memory when it says what fits. Text that is already in the chat, such as a
  file the model writes again with a few changes, comes out faster, because the
  engine tries longer pieces of it at once.
- Newer llama.cpp releases: when it starts and twice a day, Mingent asks
  GitHub for llama.cpp's latest stable release and offers it like its own
  updates: in the list on the left, with the CUDA runtime that comes with it.
  Nothing is installed until you click Update now, and the Engine button in
  Models goes back to the tested release. "Look for updates by itself" in
  Settings > General switches both off.
- A model that is newer than the engine still opens when only its picture file
  is too new: it answers, and can't see pictures until the engine is updated.
  For a model like that Mingent offers llama.cpp's newest daily build, because
  the last release often doesn't know it yet.
- When a Mingent update moves to a newer tested llama.cpp, the engine you
  have keeps working, and Models offers the new one with an Update button.
  If a model is newer than the engine you have, the error says so and takes
  you to Models.
- Downloading models: Models > Download first shows the best models that run on
  this PC, ranked by their score on the Artificial Analysis Intelligence Index
  (artificialanalysis.ai, through OpenRouter's public model list). Below them
  come the ones that are popular right now and sized for this PC (for a 32 GB
  graphics card, roughly 13B to 38B parameters), one copy of each from a
  trusted publisher, the maker's own where it comes in sizes that suit a PC.
  Models that only come too big for this PC are left out. Models without a
  score don't get a rank. Type in the
  search box to search Hugging Face as you type; models that suit this PC come
  first and say "Suits this PC". Pick one and Mingent shows a single Download
  button for the size that fits best: it reads the start of the model file to
  work out how much memory a long chat needs and which parts of the model the
  engine keeps in system memory (such as Qwen4's large n-gram table), adds the
  image file a model uses to see images, picks the highest quality that still
  leaves room for 128K tokens of chat (or the model's longest, if shorter),
  and says how many tokens fit. So a big card gets Q8, while a card where Q8
  would squeeze the chat gets a smaller size; only when nothing leaves room
  for 128K does it settle for a shorter chat. "All sizes" lists every one with the best one marked,
  each marked "Fits your GPU", "Partly in RAM, slower" or "Too big for this
  PC" ("Fits in memory" or "Tight on memory" on a PC that runs models from
  RAM). Results carry a badge: "Official" (a well-known model maker publishing
  its own model), "Trusted publisher" (a model from a well-known maker, packed
  by a well-known publisher such as lmstudio-community, unsloth or bartowski),
  or "Few downloads". A name like "Qwen3.8-4B-..." from an unknown publisher
  is not from Qwen - check the publisher before the name. Icons next to the
  name show what a model can do - a hammer for tool use, an eye for vision, a
  bulb for thinking, and a red warning when its chat template has no tool
  calls (the agent needs those); hover an icon to see what it means. The same
  icons show under On this PC. Each model shows when it was published and last
  updated, a short description from its model card, its longest context, its
  license, and for every size how much memory it needs. Several models can
  download at once, and downloads keep going when you close the library; they
  show at the top of "On this PC". Pause one to let another finish first, then
  Resume it; Cancel deletes what it downloaded. A download that was still
  running when Mingent closed, or that stopped with an error, shows there as
  Unfinished, with Continue and Delete. Downloads also resume if interrupted,
  and are checked against the SHA-256 checksum Hugging Face lists for the
  file, when it lists one; a file that does not match is deleted. Settings >
  Models > Model folder picks where new models are saved. Some repositories
  hold more than the model's sizes: a small draft model for speculative
  decoding, or the model without its MTP layers or with extra languages.
  Mingent leaves draft models out, lists the model's own sizes first, and
  names the other files by how they differ ("Q8_0 · noMTP"). "Best for this
  PC" and the memory estimates use only the model's own sizes.
- Context length: "Auto" (the default) measures the free graphics memory when
  the model loads and picks the longest context that fits, up to the most the
  model supports. Hover the ring under the message box to see how much of it a
  chat uses. Settings > Models also has fixed sizes, and "Compact" context
  memory (the default) fits about twice as much as full precision.
- Connect OpenRouter: this button is on the start page while there is no model,
  in the model menu and in Settings > Models. It opens openrouter.ai in your
  own browser. You sign in there and allow Mingent, and the key comes back by
  itself, so there is nothing to copy. The answer goes to a port on this PC
  that only this PC can reach and that closes when the sign-in is over. The
  code in it is worth nothing without a secret that never leaves Mingent
  (PKCE). The key is encrypted and saved like the others, is called "Mingent"
  on your OpenRouter account, and can be deleted there.
- "Best free model" in the model menu picks one of OpenRouter's free models by
  itself: the one with the best score as an agent on Artificial Analysis, as
  long as it reaches half of what the best model of all reaches. Below that,
  it is the most used one whose tool calls succeed at least 98 percent of the
  time. After you connect, the start page says whether its host keeps what you
  send. OpenRouter counts the requests to free models: 50 a day, or 1,000 once
  you have bought credit for $10 (as of December 2026). Mingent asks the model
  about 12 times for an ordinary job, 40 times for a big one. To stay within
  that, the agent works alone with a free model: no helpers, no second opinion
  on designs and no review of big changes. Free models are often busy. Mingent
  then asks again after 2, 5 and 12 seconds, and after that the next free model
  steps in for one answer, which the chat says. An account that has never
  bought credit starts with this choice. When the credit for another model runs
  out, the chat offers to go on with the free one.
- Claude, OpenAI, Gemini or OpenRouter: paste your API key in Settings >
  Models. Mingent checks it right away and says whether it works, and a key
  pasted in another provider's row is not sent anywhere. The link next to
  each key opens the page where you make one (Gemini keys come from
  aistudio.google.com, and free keys work, with daily limits). Change and
  Remove replace or delete a saved key. OpenRouter gives one key for models
  from many makers; Mingent lists those that can use tools, most popular
  first, with their prices, and the model menu's "All N models..." list has a
  search box.
- LM Studio is found by itself once its server runs (Developer tab there), and
  its models then show up in the model menu.
- Every chat keeps its own model. Click the model's name under the message
  box to change it; a new chat starts with the model you chose last. The
  three OpenRouter models you used last are at the top of their list.
- Thinking: next to the model's name you see how much it thinks. Click that to
  change it (off is fastest). A new level counts from your next
  message, also in the middle of a chat. Local models that always think, such
  as DeepSeek R1 and QwQ, have no off: low is their fastest. The model's
  thinking can be shown in the chat.

Dictation
- Settings > Voice switches it on. Click the microphone in the message box
  and talk: the words show up as you speak, and each sentence is written
  down again in full when you pause. Click it again or press Esc to stop, or
  send right away and Mingent sends once the last words are in. A moving
  sound wave shows that the microphone hears you. You can type and paste
  while you dictate.
- On this PC, on the processor only: the model never uses the graphics card,
  so the chat model keeps all of its memory. Cohere Transcribe 2 is the most
  accurate one and knows 14 languages; its Nano version is light and fast.
  Qwen3-ASR (1.7B, or 0.6B for older processors) knows 30 languages. The model
  runs in its own llama.cpp engine and downloads once: llama.cpp's CPU build
  from github.com and the model from huggingface.co, both checked against
  checksums built into Mingent. It stays loaded while Mingent is open, so the
  microphone starts right away, and it uses the processor only while you
  dictate. What you say stays on this PC.
- Mingent writes down speech, not noise: typing, a door or a fan is left out
  before the model hears it. "Um", "uh" and their relatives in other languages
  are left out too.
- Said on their own, between two pauses, "new line", "new paragraph" and
  "scratch that" do what they say. That works in English, Finnish, Swedish,
  German, Dutch, French, Spanish, Portuguese, Italian and Polish.
- OpenRouter: your voice goes to the speech model you pick there, with your
  OpenRouter key. MAI-Transcribe 2.5 is recommended: in Artificial Analysis'
  independent tests it makes the fewest mistakes of the speech models on
  OpenRouter, and it is one of the fastest. Mingent turns off the swear-word
  masking its provider does by default. OpenRouter bills by the length of
  the audio. The live text sends each sentence again while it grows, so the
  billed length is a few times what you say.

Read replies aloud
- The speaker button under the message box switches it on: the agent's
  answers, its questions and its permission requests are read aloud the way a
  person would read them out. The options under a question are not read, nor
  is a question you have already answered or what the agent writes inside the
  steps while it works. Prices, units, dates, version numbers, links, file
  names, keyboard shortcuts and simple formulas are said in words, emoji are
  left out, and tables, code, charts and pictures get a short line saying they
  are in the chat, in the language of the answer.
- Settings > Voice picks the model and the voice, on this PC or on
  OpenRouter, and remembers your pick for each.
  On this PC, free and offline, on the processor only: Kokoro has natural
  English voices (a 270 MB download), LFM3-Audio speaks 19 languages
  (1.4 GB, for a fast processor), and Phonon is small and quick on any PC. They run in the same llama.cpp engine as
  dictation and are checked against checksums built into Mingent.
  With your OpenRouter key: Kokoro costs about $1 per million characters, a
  tenth of a cent for a typical reply, and Gemini, Voxtral and ElevenLabs
  voices are there too. What the voice you picked doesn't speak, a Gemini voice
  reads. Without a key or a connection the Windows voice reads, in the language
  of the answer when Windows has a voice for it. LFM3-Audio gets numbers,
  dates, prices and signs as words, because it can't read figures reliably.
- Reading starts while the answer is still being written, after its first
  sentences. Settings > Voice > Speed makes it slower or up to twice as fast
  without changing the pitch of the voice.
- Clicking the speaker while it reads, dictating or sending a message stops
  the reading.

Voice mode
- The wave button in the message box starts it. Talk, and the message goes
  when you stop speaking; the answer is read aloud and the microphone stays
  open. Questions and permission prompts are read out and answered by voice,
  in the language of the chat (high-risk ones need a click). The wave moves
  with your voice only; it is grey while the agent speaks and the microphone
  can't hear you. The speaker icon under the box moves with the agent's voice.
  Talk over the agent and it stops; a cough, a door, the keyboard or a short
  "mm-hm" or "okay" only makes it speak more quietly for a moment. It waits
  longer when your sentence isn't finished. In a long job it says now and then
  what it is doing. Say "stop" to stop the agent or the
  reading and "stop listening" to end voice mode. The x next to the wave or
  Esc ends it too, and so do five quiet minutes. It needs dictation switched
  on in Settings > Voice.

Tips for local models
- Load models with a context of at least 32K tokens (64K-128K is better for
  bigger jobs). A 4K context is too small for agent work. The built-in engine's
  "Auto" context picks the longest that fits, but can go as low as 16K on a
  small graphics card.
- Models trained for tool use work best (Qwen 3, Gemma 3, Llama 3.x, Mistral,
  GLM...). The model menu marks models LM Studio says are not trained for tools.
- If a thinking model keeps running out of room before it answers, pick a
  lower Thinking level in the model menu, or load the model with a bigger context
  (the room for its answer grows with the context).


HOW IT WORKS
------------
It works like a coding agent: it looks at your files, makes a plan for bigger
jobs, edits, runs tests or builds, checks the result the way a person would
(runs the script, opens the page, clicks through the program it built) and
fixes what went wrong.

Made for local models
- Mingent does a lot of the work around the model, so smaller models get much
  further: it understands tool calls written in other agents' styles and
  repairs broken or misnamed arguments, gives the model precise hints when
  something fails (the closest matching lines when an edit misses, "did you
  mean" for wrong paths, the PowerShell version of a bash command), refuses
  placeholder code such as "// ... rest unchanged", checks JSON / XML / bracket
  balance after every write, and nudges the model when it stops early, forgets
  its checklist, or says "done" without having tested anything.
- When a step keeps failing the same way, Mingent tells the model what is going
  on and what else it can try (another route, or asking you), instead of
  letting it repeat itself. A repeated step is only stopped when it keeps
  giving the same result: another screenshot of a page that changed, or
  another key press, always goes through. Runs that only update the
  checklist or repeat an approved plan, and research in plan mode that never
  ends, are stopped after a few rounds, and the agent says where it is.
- For anything that changes (versions, prices, who runs what, rules), the
  agent looks it up instead of trusting what the model learned in training:
  one search for a simple fact, many for research, reading the pages that
  matter rather than the snippets. It checks its answer against what it
  read, and ends with links to its sources.
- Web search runs in hidden pages of the built-in browser, several searches
  side by side: Google first, then Bing, then DuckDuckGo when Google has
  nothing. Mingent opens the best results itself and gives the agent the
  passages that answer the question, with the address of each page, which
  usually takes three to five seconds. When Google answers with a CAPTCHA,
  Mingent asks you to solve it in the browser pane and carries on with Google
  once you're through; "Skip Google" searches with Bing instead and doesn't ask
  again for 30 minutes. When nobody is at the PC, it goes on with Bing after a
  short wait. From a page the agent gets the main text, the tables and the code,
  or only the passages about what it looks for, and several pages at once. It also reads PDF, Word, Excel and PowerPoint files, and shows a
  picture to models that can see pictures. Searches use the built-in browser's
  own sign-ins: if you signed in to Google there, they show up in that
  account's search history like your own. When the browser is off, searches go
  to DuckDuckGo, DuckDuckGo Lite and Bing directly. Results that have nothing
  to do with the query are left out (search engines sometimes answer automated
  searches with unrelated pages).
- Its memory of the conversation is kept in the shape the model's cache
  expects, so long sessions don't reprocess the whole chat at every step.
  The line under an answer shows how much of the input came from the
  cache, when the provider reports it.
- It recovers from the ways local servers fail: a reply that runs out of room
  while still thinking is asked again with more room or told to think more
  briefly, a reply the server could not parse is retried, a tool call cut off
  by the output limit does not break the chat, models whose templates need
  strict user / assistant turns (Mistral Small 3.2, Ministral 3) work after
  tool results, and tool output too dense for the context is cut to fit using
  the server's own token count.
- A lost connection or a busy server doesn't end a job. The status line says
  what Mingent is waiting for, and it carries on as soon as the model can be
  reached again, for up to a quarter of an hour. A limit that only starts
  again later ends the wait: the message then says when.
- While Mingent works or downloads a model, this PC doesn't go to sleep by
  itself. The screen may still switch off. When Windows draws no pages then,
  the agent tells you that it could not check how something looks.

Data, PDFs, pictures and programs
- Nothing gets installed for any of this: it uses parts of Windows and
  Mingent's own code.
- Files: the agent moves, renames, copies and sorts files in one step, for
  example a full Downloads folder, and Undo puts everything back. Files that
  belong to Windows and downloads that are still running stay where they are.
  The same change in many files is one step too, such as a new phone number on
  every page of a website.
- Slow commands, such as a long build, go on in the background when they take
  too long. The agent does other things meanwhile and is told when they end.
- Tables: the agent loads CSV, TSV, Excel and JSON files into a database and
  looks at them first: doubled rows, one name written in several ways, slipped
  decimals, gaps, a total in the middle of the data. Then it answers with SQL.
  Statistics are built in (median, percentiles, correlation, trends), it reads
  numbers and dates written the European or US way, and it tests whether a
  difference is real or chance. Forecasts come with a range, and with how well
  the same method would have done on the past.
- Spreadsheets: Mingent works out the formulas of a workbook itself, so the
  agent sees results without Excel and finds what is wrong: errors, numbers
  saved as text, sums that leave a row out. New workbooks get number formats,
  column widths, frozen headings and charts. You can open Excel files in
  Mingent and look at every sheet.
- Charts: bars, lines, areas, points, shares, distributions, ranges and more.
  The agent has the chart checked before you see it. Documents, slides, web
  pages and spreadsheets use the same charts. They are saved as PNG or SVG.
- PDFs: it looks at pages as pictures when the model can see pictures, so it
  can read drawings, charts and scans, and it reads scanned pages with
  Windows text recognition. It replaces words and amounts where they stand, in
  the same typeface, highlights and underlines with notes, signs with a picture
  of your signature, fills in forms, and adds page numbers, stamps and
  watermarks. Names, e-mails, phone and account numbers are blacked out so that
  the text is gone from the file and not only covered. It merges, splits, picks,
  rotates and shrinks PDFs, locks them with a password or only against changes,
  and says word by word what changed between two versions.
- Photos: it looks at a photo first and measures it (light, colour cast, tilt,
  noise, sharpness, faces), then changes what the picture needs: light, colours,
  a crooked horizon, leaning walls, noise, one colour alone, or only a part like
  the person, the sky or the background. A whole folder can get one look, and
  one photo the look of another. A second editor compares the result with the
  original before you get it. Your original stays as it is.
- It cuts out people, animals and things with their hair and fur, puts them on
  another colour, another photo or a blurred background with a shadow that
  belongs there, and makes a set of shop pictures alike.
- It takes things out of a photo (a stranger, a cable, a date stamp) and fills
  in what was behind, makes small pictures bigger, and repairs old ones.
- Paper: it finds the page in a photo, flattens it, evens the light and saves
  a clean picture or a PDF you can search. Several photos become one PDF.
- Screenshots: arrows, numbers, frames, enlarged places, a margin with a
  shadow. Names, addresses, e-mails, phone and account numbers and faces are
  covered with solid colour, because blurred writing can be read again.
- All of that is worked out on your PC. New pictures need a picture model: with
  an OpenRouter key Mingent can ask one, and it always tells you the price and
  asks before. You can give the exact size, like 1080 x 2400 for a phone.
  Pictures you give it to change then go to that model too.
- App icons in every size for Windows, websites, iPhone, Android and Mac from
  one picture, files of at most so many kilobytes, text in pictures, and other
  formats: it opens WebP, HEIC, AVIF, JPEG XL and camera RAW files through
  Windows, and saves JPG, PNG, WebP, HEIC, GIF, BMP, TIFF, ICO and PDF. The
  place where a photo was taken is left out unless you want it kept.
- Programs: for calculations and bigger jobs the agent writes a short C#
  program. Mingent builds it with the C# compiler that is part of Windows
  and runs it in its own process with a time limit. In Manual mode it asks
  first and shows the program; Allow for this chat covers the agent's later
  programs in that chat. A program that starts other programs, calls
  Windows directly, changes the registry or deletes files always asks.
- Documents: letters, invoices, offers, contracts, forms, CVs, minutes and
  reports are laid out as pages first, with rules for paper: the size of the
  page, margins, headers and footers, page numbers, a contents list with real
  page numbers, headings that never stand alone at the foot of a page. The same
  page is then saved as PDF, Word or PowerPoint. In Word and PowerPoint the
  headings, texts, lists, tables, charts, speaker notes and fields are real ones
  that you can change, and the typefaces are put into the file. Forms can be
  filled in on the screen, as a PDF and in Word.
- Office files: it changes existing Word, Excel and PowerPoint files in
  place and keeps their styles and layout: it replaces text, adds and
  removes paragraphs, table rows and slides, sets cells, adds rows above a
  total with the formulas following, formats, puts in pictures, headers and
  footers, and gives charts new data. In Word files it can work with tracked
  changes and comments, so that the other side accepts or refuses each one, and
  it can take over or refuse all changes at once.
- Mingent draws the pages of Word and PowerPoint files itself. The agent checks
  its work on them, the card in the chat shows them, and you can page through
  them without Office. Word can break a line a little differently.
  Decks can use a light, dark, warm or ocean theme with an accent color.
- Design: websites, app screens, Windows programs, posters, flyers, social
  posts, slides and documents. The agent gets a design guide and a proposal
  from a second designer first. It finds photographs and old prints on the web.
  Ask for pictures that are free to use, and it takes only those, from Wikimedia
  Commons, the WordPress Photo Directory, Openverse, the Cleveland Museum of Art
  and NASA, with the credit where the license asks for it. From the photograph Mingent works out several layouts for the
  first screen of a website, a poster or a title slide, with the subject cut
  out and the colours taken from the picture, and a second designer chooses
  one. Sections and slides that follow the same lines are ready to be filled.
  Screens of web apps and windows of Windows programs are worked out from what
  will stand on them, in several looks: a list, a dashboard, a table, people, a
  board, a calendar, settings, a timer, a form, a plan, a sign-in page, steps,
  a chat, an editor. Tables count what is late, finish an entry with one click
  and know real days. Programs can remind you every day: they then start with
  Windows and sit beside the clock, after asking you. Buttons, dates and
  messages come in the language of the page. Finnish, Swedish, Norwegian,
  Danish, German, Dutch, French, Spanish, Italian, Portuguese and Polish are
  built in; for any other language Mingent asks your model once and keeps the
  answer. Websites can take bookings with a calendar. Menus and price lists are
  fitted to their pages.
  Typefaces from Google Fonts are saved beside the page, so the finished page
  doesn't contact Google.
  It checks what it made: it opens a page on a phone and a desktop size,
  measures contrast, sizes, spacing and alignment, and looks at it. A second
  designer and a copy editor (separate requests to the same model) say what
  is still wrong. It does the same for finished videos, PDFs, pictures, Word
  and PowerPoint files. Posters and slides are saved as PDF or PNG in their real
  size, reports as PDF with page numbers. If your project has its own look,
  the agent stays inside it.
- 3D models: it designs parts in an OpenSCAD-style language with BOSL2's
  common parts built in, and saves 3MF, STL or STEP (SVG or DXF for flat
  shapes). A part in several colours is one 3MF file with every colour on its
  own filament. If you say which Bambu Lab printer you have, the file opens in
  Bambu Studio with the right settings, ready to slice. Mingent never sends
  anything to a printer. It rounds or chamfers any edges of a finished part
  exactly, inside corners and curved faces too, and makes screws and threads,
  screw holes, gears, worm wheels, grip textures, reliefs, swept and blended
  shapes. It opens STL, 3MF, OBJ and STEP files, also CAD files from makers
  with every part in its place, to change them or to build around them. It
  looks at the result from four sides, from any angle, up close, see-through
  and in cut views, next to a photo or sketch you give it. It tests what it
  designs: thin walls, overhangs and the best side to print on, how the parts
  of an assembly fit and the gaps between them, whether a lid opens, a drawer
  slides or a cap unscrews without hitting anything, and how much weight,
  torque or impact a part takes: the weakest spot, how far it bends and how
  many times the load it holds, for the material, walls and infill you print
  with. It lists every place where two parts touch. The strength is an
  estimate; test a part before people or valuables depend on it. Things are
  also built from boards, from sheets for a laser cutter and from parts you
  buy. You get a cut list, a plan of how the pieces fit on the boards or
  sheets, the outlines for the laser, a shopping list and the order of
  building with a picture of every step. The viewer takes a model apart and
  puts it together again. A change to a saved model changes only the lines it
  needs. A second designer proposes an idea before the agent starts and looks
  at the pictures afterwards the way a customer would (separate requests to
  the same model).
- Video and sound: it looks into your recordings first: frames of every shot,
  what is said and when, the pauses, how loud it is, the beat of music. Then it
  cuts them by the clock or by what is said, takes out long pauses and ums,
  lays other pictures over somebody who goes on speaking, zooms, and changes
  the speed without changing the pitch. Wide recordings are cropped for upright
  videos around the face or the action. It evens out light and colour and takes
  noise out of a voice. A clip that is dark, noisy or soft is corrected like a
  photo, the same over its whole length, and a sign, a cable or a stain can be
  taken out of it, also when the camera moves. That works for things that stand
  still in the scene; look at the places where somebody passes in front of them.
  It hides faces, number plates and names with a blur that follows them (look
  at the result yourself: a face from the side can be missed), beeps words
  out, lowers a voice so that nobody recognises it, steadies a shaky
  recording, stays with somebody who moves, goes closer to one place of a
  screen recording, plays backwards and lets a picture stand still. Two
  recordings run side by side or one small in a corner, two cameras and a
  separate microphone are lined up by their sound, a green or blue screen is
  replaced by your picture or video, and a logo stays in a corner. A folder of
  pictures becomes a timelapse. All of this is worked out on your PC.
  It finds footage on the web as well: it looks at the shots of several videos
  with their times and takes the best of them. What only plays inside a page is
  recorded while it plays.
  What has to be explained it designs as a page of its own and films it picture
  by picture, with recordings and photographs inside it. A program or
  website of yours it films by using it: the mouse really clicks and types, and
  the camera follows. What the program saves in the browser meanwhile stays in
  the film, your own data in it aren't touched. Captions come by themselves,
  people get a name tag, music gets quieter while somebody speaks and the cuts
  follow its beat. The words of a recording are written down by the speech model
  you picked for dictation; if that one doesn't know the language, one at
  OpenRouter does it. A text can be spoken, by the voice picked in Settings >
  Voice; if it doesn't speak the language, a Gemini voice does (OpenRouter, one
  or two cents a minute). A text alone becomes a sound file.
  What can be counted is shown itself: one thing is cut out of a photograph and
  piles up exactly as often as the number says.
  A film with scenes or words comes back as a storyboard first, measured by the
  same rules as the design tool's pages, and a second editor and a copy editor
  (separate requests to the same model) say what is wrong with it. Films are
  saved as MP4 or GIF, sound as M4A, MP3 or WAV, all with Windows' own codecs,
  and nothing has to be installed.
  Small jobs are done in one step: cutting, joining, turning, mirroring,
  cropping, taking black bars off, a GIF, a single picture as JPG or PNG, only
  the sound, or a file of at most so many megabytes. A plain cut keeps the size
  and the sound of the recording. When it starts at the beginning, or when more
  than five minutes stay, MP4 and MOV files are cut without encoding them again,
  which takes seconds. A long one then begins at the closest key frame, a few
  seconds early at most, and the agent tells you. HDR recordings are turned into
  the colours of ordinary screens.
  About 60 recorded sounds come with Mingent. For others, and for music, it
  searches the web, and it has a list of recordings on Freesound and music on
  archive.org. Ask for sounds and music that are free to use, and it takes only
  those and tells you whom to name.
- Math, QR codes and barcodes: its programs solve equations, optimize, fit
  curves, integrate, convert units and work with matrices, and make and read
  QR codes and barcodes.
- Pictures and charts the agent makes show up in its answer; click one to open
  it. Below the answer are the finished files, what you asked for first. Web
  pages, PDFs and programs the agent checked show a picture of themselves. A
  3D model gets a picture that opens a viewer to turn it. A video plays right
  in the chat: click it to play or pause, double-click to open it in a window,
  and press F there for full screen. The volume is beside the time. Videos play with the codecs in Windows;
  one it can't play opens in your video program.

Helpers
- For bigger jobs the agent can hand a focused task to a helper: an "explorer"
  that researches code or the web, a "reviewer" that checks finished work and
  runs it, or a general helper. Each helper starts with a fresh, empty context
  and only its short report comes back, so the agent's own context stays small
  - which matters a lot for local models.
- A reviewer works in a copy of the work folder that is thrown away
  afterwards, so its tests leave nothing behind and touch none of your data. A
  program with a window, made in the chat, it tries out by clicking and typing
  in it.
- Helpers search the web in the built-in browser without showing it, like the
  agent does.
- Reviewers and general helpers check web pages in the built-in browser. A
  reviewer only opens pages on this PC or the local network there, so it
  can't change anything on websites you are signed in to. Mingent doesn't let
  helpers open Chrome, Edge, File Explorer or other programs of yours, and dev
  servers they start don't open a browser either. When a helper has used the
  browser, the agent reads the page again before it clicks or types there.
- After the agent changes a lot of code, a reviewer checks the work before you
  get the answer (Settings > Agent > Tools to switch this off). The agent's
  answer waits inside the line of steps while the review runs. When the review
  finds nothing, that answer is shown as it is, and the line of steps ends
  with "reviewed". When it finds problems, the agent fixes them and writes a
  new answer about the whole task, so you never have to open the steps to
  understand the answer. The same goes when Mingent sends the agent back to
  work, for example to test its changes: the chat shows one answer, the last
  one, and the answer it replaced doesn't stay among the steps. The reviewer
  checks that the finished work works and does what you asked; it doesn't do
  the task again. A small change that the agent made without running anything
  is reviewed by reading only, so the reviewer asks you for nothing. For
  bigger work it reads first and re-runs only the checks that matter. It
  leaves a page that is open for you in the browser as it is.
- Each step a helper takes shows as a row under its card, while it works and
  later. If you send a message while a helper works, the helper keeps going
  in the background and the agent answers you; the report is added when the
  helper is done. Stop ends background helpers too.
- With a local model, helpers run one after another on the same loaded model,
  so they need no extra graphics memory, only time. With Claude, OpenAI,
  Gemini or OpenRouter, explorers can run at the same time; reviewers and
  general helpers run one at a time, since they share the browser and the
  work folder.
- With Claude, OpenAI, Gemini or OpenRouter, the agent can also start an
  explorer in the background and keep working while it researches. Its report
  shows up in the chat when it is done, and the agent waits for it before it
  gives its final answer.

Tools
- Every tool the agent has is part of Mingent's own C# code: there are no
  plugins, no MCP servers and nothing that is downloaded while it runs.
- With Claude, OpenAI, Gemini or OpenRouter, the file reads, file searches and
  page reads the agent asks for in one step run at the same time, up to six at
  once. A read that comes after a change in the same step waits for that
  change. With a local model they run one after another.
- Each tool's description takes room in the model's context, which matters
  with a small local model. All of them together take about 12,500 tokens. With
  a context under about 45,000 tokens Mingent sends only as many as fit into a
  quarter of it, the ones for files, commands and the web first, and tells the
  agent what is missing, so it doesn't promise a 3D part it can't make there.
  Settings > Agent > Tools switches whole groups on or off and shows what each
  one costs. The longer guides, for example for design or 3D, are read only
  when a task needs them.
- With web search and pages off, the agent still opens addresses on this PC
  and your local network, such as a development server.

Memory
- The agent remembers lasting facts about you and this PC between chats (your
  hardware, installed tools, where projects live, how you like things done),
  and it can look things up in your earlier chats.
  Settings > Memory shows everything it saved; edit or delete any line, or
  switch memory off. It refuses to save facts that look like passwords or
  keys. Temporary chats don't use memory at all.

Scheduled tasks
- Mingent can start tasks by itself: every day, Monday to Friday, every
  week, every month or once, at a time you choose. Ask for one in any chat,
  or type /schedule to set it up yourself. You write what to do the way you
  would ask in the chat.
- As soon as there is one, "Scheduled" stands in the list on the left, above
  Models. It shows all of them, each with a switch, and a click opens one to
  change or delete it.
- A task runs while Mingent is open. Each run is a new chat named after the
  task. It starts when the agent is not busy and you are not in the middle
  of something in Mingent: no half-written message, no question waiting,
  and Mingent either in the background or left alone for five minutes (one
  minute when the chat on screen is empty). A run that was missed while
  Mingent was closed is made up for once, the next time it is open.
- A run works like a task you start yourself. In Manual mode it waits for your
  OK, and the taskbar button flashes to show that it is waiting.
- A task works in its own folder, Files\Scheduled tasks\<task name>, which
  keeps what every run makes in one place, or in a folder you choose for it.
  When a chosen folder can't be used (a drive that is not plugged in, a
  folder that was moved), the run is skipped and a chat with the task's name
  says so.
- You can also ask the agent to set one up ("every weekday at 8, check my
  site and write what changed to site.md"). It can add, change, pause,
  remove and list tasks. Before anything is saved, Mingent shows you the
  task's name, when it runs and the whole instruction, and waits for your
  OK. In Full auto it is saved without asking, and you find it under
  Scheduled in the list of chats. Helpers can't schedule tasks. Tasks are
  saved on this PC only.

Programs on your PC
- The agent does a job with its file, command and browser tools when they
  can do it. It uses programs on your PC when they can't, or when that is
  the natural way: you talk about a program you have open, a job goes across
  several programs, or something only shows in a program's window. It asks
  for what the job needs before it starts, and the question shows its reason.
- It can open a program by its name in the Start menu, such as Calculator
  or Excel. Mingent asks first, except in Full auto, and in Auto while
  "Starting and using other programs" is off in Settings > Safety, as it
  is with Risky steps (Auto asks again once the chat has read a web page,
  a file from outside or another program's window). After your OK the agent
  sees that program's windows and can click and type in them until the chat
  ends, without a second question. A program that starts through a launcher,
  such as a game from Steam, counts too when it starts within three minutes
  and its window or file carries the program's name.
  Browsers, terminals, File Explorer, mail
  and chat programs and Windows' own tools (Settings, Task Manager, the
  registry editor and the like) are restricted: the agent is refused, and
  tells you about the "Restricted programs" switch (below) when you asked
  for one of them. Password managers, money and remote-access programs, the
  Store, Windows' sign-in and admin prompts, the Windows Security app and
  Mingent itself are never handed to the agent: the ones Mingent knows by
  name are refused before they open, and any other one stays out of the
  agent's reach after it opens. A program that was already running belongs
  to you: the agent has to ask for it (see "Programs you opened yourself"
  below).
- Restricted programs (Settings > Agent > Tools, off by default): switch
  this on when you want the agent to work in your own browser, File
  Explorer, a terminal, a code editor, a mail or chat program or one of
  Windows' own tools. It still needs your OK for each program, in each chat,
  also in Full auto, and the question says what is at stake: in your own
  browser the agent can act on any site you are signed in to, in a terminal
  its commands run without Mingent checking them, in a mail or chat program
  it can send messages as you. For the web the agent keeps using its own
  browser unless you ask for yours. A terminal or File Explorer window
  has to be one you opened yourself; for its own commands the agent opens
  its own terminal, where Mingent checks them. Password managers, money and
  remote-access programs, the Store, Windows' sign-in and admin prompts,
  the Windows Security app and Mingent itself stay off limits with the
  switch on.
- A program that runs as administrator, such as Task Manager, can't be
  clicked or read by a program that doesn't, so it is out of the agent's
  reach unless you start Mingent as administrator. The agent says so and
  does the job another way, for example ending a program with a command.
- With a model that can see images, it can see all the windows it may use
  in one picture, each where it is on the main screen, to find its way
  between them. The picture is put together from those windows only, each
  read from the program itself. Your other windows, the taskbar and the
  desktop are never in it, also where one of your windows is in front. To
  click or type, it still reads the one window it works in.
- It can start a desktop program it wrote, read its window (buttons, fields,
  menus, tables row by row), click and type in it like a person, several steps
  in one go, and take screenshots (with
  models that can see images), also a close-up of one part of the window, or
  of one control it found in the window, when something is too small to read.
  It presses any key or shortcut (matched to your keyboard layout), holds keys
  down (up to 10 seconds at a time), also several at once (Shift+W, W+D),
  right-, middle-, double- and triple-clicks, clicks with Ctrl or Shift held,
  presses and holds, scrolls, hovers and drags, and moves the mouse by a set
  amount, the way 3D games turn the view. A pointer in your accent color shows
  where it points and clicks. This moves your real mouse pointer and sends
  real key presses to that window, so before each step it waits until you have
  left the mouse and keyboard alone for a second (four seconds at most), and
  it stops typing as soon as another window comes to the front. It is told
  never to fake input with PowerShell SendKeys and the like, which would go to
  whatever window has focus. Keys that act on Windows itself (the Windows key,
  Alt+Tab, Ctrl+Esc, Ctrl+Shift+Esc, PrintScreen) are refused, and pasting
  your clipboard into a program asks first, unless the clipboard still holds
  what the agent itself just copied.
- Without "Restricted programs", it only ever controls programs started by
  its own commands while Mingent runs, also in an earlier chat - never
  browsers, mail, chat or system tools - and it asks before using a
  program that is not part of the project in the workspace. Programs that
  Windows opens for one of its commands (Store apps such as Calculator, or a
  program opened through a file type) count as its own when they start while
  that command runs; because such a program can't be fully told apart from
  one you opened at the same moment, Mingent asks before the agent looks at
  it, also in Auto mode, unless you switched off "Starting and using other
  programs" in Settings > Safety. Programs that were already open stay off
  limits until you allow one (next point).
- Programs you opened yourself (Settings > Agent, on by default): the agent
  can list the programs you have open, by name only, and ask to use one.
  Mingent asks you for each program, once in each chat, even in Full auto,
  and the agent sees its windows only after you allow it. Browsers, File
  Explorer, terminals and code editors can only be looked at, because a
  click there can run a script or a command, and mail, chat, AI chat apps
  and Windows' own tools are not offered - unless "Restricted programs" is
  on. In any other program you allow, the agent can do whatever the program
  can do, macros and scripts included; the question says so. Password
  managers, money and remote-access programs, Windows' sign-in and admin
  prompts, the Windows Security app and Mingent itself are never offered;
  Mingent knows them by their program names, so check the name in the
  question. When a chat
  that has read web content goes on to click or type in a program you
  allowed earlier, Mingent asks once more. The agent always says which of
  your windows it means, and Mingent doesn't rearrange them. Switching this
  off ends what you allowed in open chats.
- When you name a program that is open already, the agent asks for that one
  and works with what is in it. It starts a program only when it isn't
  running, or when you want a second one.
- It can open its own terminal window (Windows Terminal, or a console where
  that is missing) and type commands there while you watch, for example to
  manage a server over ssh. Before Enter, and before any other key or click
  that could run the line, Mingent checks the command the way it checks the
  agent's other commands and asks before risky ones. On a server reached with
  ssh, commands that only look around (ls, cat, logs, status) run without
  asking in Auto mode and anything else asks, unless you switch off "Changes
  on servers over ssh" in Settings > Safety; reading password, key or token
  files there asks like it does on this PC. After keys Mingent can't follow
  (history, Tab completion, clicks), the next Enter or special key asks, also
  in Auto mode, and a line you refuse is cleared so it can't run by accident.
  The agent can't paste into a terminal. Terminal windows that were already
  open stay off limits. Windows Terminal runs all its windows in one
  program, so a window you open in the moment before the agent's appears
  could be taken for the agent's; Mingent asks before the agent types in each
  terminal window. A Windows Terminal window the agent opened stays open
  after Mingent closes, with whatever runs in it, so close it yourself.
- When the agent starts working in a program's window, Mingent takes one
  half of the screen and the program the other, wherever the two were, and
  Mingent gets its old size back when the program closes (unless you moved
  it meanwhile). A program that can't get that narrow keeps the width it
  needs, and Mingent takes the rest. Each window is placed once per task, so
  you can move it afterwards. For a program the agent started itself, this
  happens before Mingent asks you anything about it, so the question isn't
  hidden behind the program. For a program Windows opened for one of its
  commands, or one you opened yourself, Mingent asks first, comes to the
  front to do so, and moves the windows after you allow it.
  Settings > Agent > "Put Mingent and the program side by side" turns this
  off.
- A program that fills the whole screen, such as a game, stays that way while the
  agent uses it: Mingent looks at its picture and clicks and types into it. "Small
  window on top" in the three dots of the chat makes Mingent as small as a phone
  and keeps it in a corner above everything.
- While it uses a program, that window has an outline in your accent color
  and a small "Mingent" tag. Clicks go straight through the outline, it
  shows in your screenshots and screen recordings but never in the agent's,
  and it fades when the agent is done. When the program opens a Save or
  Open dialog, the agent works in the dialog, and it asks you before typing
  in it (the same Settings > Safety row decides this in Auto mode).


MANUAL, AUTO OR FULL AUTO
-------------------------
- The button under the message box decides how much it asks: Manual, Auto or
  Full auto. Every chat keeps its own mode. A new chat starts with Manual or
  Auto, whichever you picked last, and never with Full auto.
  Manual: it asks before running a command, before using the
  internet, and before changing files outside the workspace. Each request is
  a card in the chat with Allow / Allow for this chat / Deny. Allow on a
  site in the browser covers the rest of that task, and so does Allow on
  writing into a folder outside the workspace (that folder, not the ones
  inside it) and Allow on clicking and typing in a program or in its file
  dialog. Files the agent made in the same task, and pages it made or
  changed in that task, need no question to delete, to give to a page on
  this PC, to run console code in or to click a button there whose label
  sounds like paying.
  Auto: it works on its own and asks only before risky things
  (see below).
  Full auto (red): it asks nothing at all, in this one chat. It warns you
  the first time and goes back to Auto when you close Mingent; click the red
  Full auto under the message box to change it sooner. With a local model it
  also points out that smaller models are easier for a web page to trick, so a
  frontier model such as Claude, GPT or Gemini is the safer choice.
- "Auto asks before" in Settings > Safety picks how careful Auto is: Risky
  steps (the default), Most steps or Your own choice.
  Risky steps asks about every kind below except starting and using other
  programs and downloading programs and archives in the browser; Most steps
  asks about all of them. The switches under it, one per kind, show what
  the picked level asks about. You set them with Your own choice, and
  Mingent keeps your switches while another level is picked:
    Installing software and packages
    Starting and using other programs
    Deleting widely or outside the work folder
    System changes, admin rights and hidden code
    Passwords, keys, the clipboard and Mingent's own data
    Uploading, publishing and rewriting git history
    Changes on servers over ssh
    Payments, passwords and account actions
    Downloading programs and archives in the browser
    Running code in the browser console
- These rows also cover commands that hide what they do or reach outside the
  work folder: deletes of files picked by another command, a loop or a script
  outside the work folder, commands that delete, empty, replace, move or
  rename files outside it (except in the temp folder), emptying the whole
  work folder, throwing away changes git hasn't saved, links or junctions
  to other folders, robocopy /MIR, emptying the Recycle Bin, generated or
  encoded code, and anything that touches Mingent's own settings, chats or
  browser data. Uploading covers curl and PowerShell uploads, scp and rsync
  to another computer, the upload commands of aws, az, gsutil and rclone,
  and putting a site online with vercel, netlify, firebase or wrangler.
  Switching a row off stops those questions too.
- Sending one of your saved API keys to a website or over the internet asks
  first in Manual and Auto, and is refused in Full auto. The check looks for the
  key as written, so a command or script can get past it.
- A password, key or token the agent read in this chat (a line like
  "password: ..." in a file, a command's output or a program's window) asks
  first in Manual and Auto before it goes into a web address, a web search or
  a field on a website. Pages on this PC don't ask. The check looks for the
  value as written.
- These checks read the command; they catch common mistakes and tricks, but
  they cannot see every possible command or what a script does once it runs.
  Auto is for work you trust and Full auto for work you can afford to lose;
  use Manual when in doubt.
- Code the agent runs in a web page's console that only reads the page,
  as Mingent reads it, runs without asking in Auto; it can't send anything,
  change the page or read cookies, saved data or form fields. PowerShell
  commands that only read, such as Get-ChildItem, Get-Content, Import-Csv
  or Get-Process, also in short scripts with variables, loops and filters,
  run without asking in Auto even after the agent read web content. They
  still ask when they touch keys, passwords or app data, reach another
  computer, or read many files outside the work folder at once.
- Prompt-injection guard (on by default): web pages can contain text written to
  trick an AI. A page from a file on this PC counts as web content only when
  it loads something from the web or the file is in Downloads or a temporary
  folder, the same as reading the file. A page on a server the agent started
  in its work folder, and a program it built there, don't count either. Once
  the agent has read web content
  in a chat, Auto mode asks
  again before commands that could change things or reach the internet,
  before writes outside the workspace, before
  changes to your skills (the agent follows them in later chats, so in any
  mode but Full auto Mingent asks), before changes inside a project's .git
  folder (git runs the hooks and settings there without showing them), before
  everything in the list above (also rows you switched off), and before
  opening addresses or searches that carry a lot of data, something that
  looks like a password or key, or data hidden in a long site name. Text
  read in a program's window or a file the agent didn't write counts the
  same, except that what a program shows doesn't count against using that
  same program: reading Calculator doesn't make it ask before clicking on in
  Calculator, but it does before opening or using another program, and
  before a file dialog, which can open or save files anywhere. Page
  text is passed to the model marked as untrusted data, with a note not to
  follow it, and that includes page text that shows up in error messages. A
  model can still be fooled.
- In every mode, also Full auto, the agent's own file tools never write into
  Windows, Program Files, the Startup folder, shell profiles or Mingent's own
  Data folder, also not through a link or junction that points there.
  Changing Mingent's program files (Mingent.exe, the src folder) asks first,
  also in Auto.
  Commands are checked by the rows above instead: in Full auto they run
  without asking, and only Windows' own permissions protect Windows and
  Program Files. So don't start Mingent as administrator.
- Sandbox (Settings > Safety, experimental, off by default): the agent's
  commands run with low rights. They can still read files and use the
  internet, but they can change files only in the work folder and in
  Mingent's own temp and cache folders (in its Data\Sandbox folder), and
  they can't change other programs, your settings in the registry, or
  Mingent's own data, nor read Mingent's settings, keys, chats or notes
  backups. They can read the built-in browser's data, which Mingent leaves
  alone so the browser keeps working.
- To let commands work in a folder, Mingent allows low-rights programs to
  change files there, except its .git folder, files linked from elsewhere and
  links to other folders. It never does that for a whole drive, your user
  folder, Desktop, Documents, Downloads, OneDrive, a Windows or program
  folder, or the folder Mingent runs from (except its Files folder); commands
  then can't change files there at all. The change stays when you turn the
  sandbox off; it only lets low-rights programs write there.
- A command runs outside the sandbox only after you allow that command, or
  in Full auto: when the agent asks for it, when Mingent asks about the
  command anyway (installs, opening programs), or when the sandbox can't
  start. A row you switched off in "What Auto asks about" keeps such
  commands in the sandbox instead of letting them out without asking.
- The sandbox limits what a command can change, not what you run later: a
  script or program a sandboxed command changed in the work folder does
  whatever it now says when you or another program run it. If a sandboxed
  command replaces the work folder's .git folder, Mingent tells you, because
  git run outside the sandbox would then use its hooks and settings.
- A drive without file permissions (exFAT or FAT32, as on many USB sticks)
  has nothing the sandbox can use, so it can't keep commands away from
  Mingent's settings, keys and chats there. When Mingent runs from such a
  drive, commands ask first with the sandbox on, also in Auto.

Undo
- After each reply that changed files with the agent's file tools, "N files
  changed - Undo" takes back what those tools did: restores the old file
  contents, brings back the files and folders it deleted, and moves files it
  created to the Recycle Bin. Changes made by commands it ran (a build, a
  script, Remove-Item) cannot be undone. Edits to open Notes tabs are also
  normal undo steps (Ctrl+Z). Undo stays when you switch chats, until
  Mingent closes.
- The agent is told to delete with its own delete tool, which moves files to
  the Recycle Bin. Undo brings them back too, except files over 32 MB and
  folders over 2,000 files or 64 MB, which come back from the Recycle Bin.
  Files deleted by a command (Remove-Item, del, a script) are gone for good.
  The delete tool never deletes a whole drive, your Windows folders or the
  workspace itself, and outside the workspace it asks first, also in Auto
  mode, unless you switch off "Deleting widely or outside the work folder".
  In Auto, a command that deletes inside the workspace, or a single file in
  the temp folder, does not ask.
- By default files are saved after the agent edits them, so tests and builds
  see the new code (Settings > Agent to switch this off).

Workspace
- Every chat works in its own folder in the Files folder in Mingent's folder
  (changeable in Settings > Agent), named after the chat, such as
  Files\Fix the login bug. It is made when the agent writes the first file,
  so a chat that makes nothing leaves nothing behind. Deleting a chat
  deletes its folder too, and the delete question says how many files are
  in it; archiving a chat keeps it. A temporary chat's folder goes when the
  temporary chat ends. A folder a scheduled task works in stays.
- To work on files you already have, tell the agent where they are; it can
  read and change files anywhere it is allowed to. To make another folder
  the chat's work folder, so the agent changes files in it without asking
  each time in Auto, use "Work in another folder..." in the chat's "..."
  menu; "Work in its own folder again" switches back. Deleting the chat never
  deletes that other folder. A whole personal folder such as Documents,
  Desktop or a drive can't be a work folder; choose a folder inside it.
- Files open in Notes count as part of the work folder, so the agent can
  change the file you are working on without asking. Unsaved Notes tabs can
  be read and edited too: it refers to them by their tab name.
- Folder notes: ask it to "remember" something about a folder and it writes
  it to MINGENT.md in the work folder; it reads that file at the start of
  every request there.
- Project instructions: when the folder has an AGENTS.md (or a CLAUDE.md),
  the file many coding agents read for how to build, test and write code in
  a project, the agent is told where it is and reads it before it changes
  the project's code. That costs one line of the model's context until
  the file is needed. Mingent looks in the work folder and, inside a Git
  repository, in the folders above it up to the repository's top folder;
  the nearest file counts. The file can't change the agent's safety rules
  or allow anything on your behalf, and what you say in the chat comes
  first.
- Skills: a skill is a how-to for a job that comes up again, written once
  as a Markdown file ("how we write release notes", "how to make the weekly
  report"). Type / in the message box and your skills show up next to the
  commands; pick one and add what this run is about. /skill starts a new
  one in Notes, and you can ask the agent to save what it just did as a
  skill. Skills live in the Skills folder inside the Files folder
  (Settings > Agent). The agent only gets one line per skill, its name and
  when to use it, and reads the file when a task matches or when your
  message starts with /name. A skill folder made for Claude (a folder with
  SKILL.md in it) works too: put it in the Skills folder.
- Selected text in Notes is sent with your message (the chip above the message
  box shows what; click its x to leave it out).


THE BROWSER
-----------
- A real Chromium-based browser (Microsoft Edge WebView2, part of Windows 11 and
  current Windows 10) in a pane next to the chat. The agent can open pages, read
  them, click, type, scroll and take screenshots (with models that can see
  images); you watch it happen and can take over any time.
- Parts of a page that come from another site (an embedded form, editor,
  sign-in button or cookie question) are read with the page, and the agent
  clicks and types in them as in the rest of it. Up to six such parts are
  read at a time, those on screen first, and advertising is skipped.
- To websites it looks like ordinary Microsoft Edge: Mingent adds nothing to
  the pages and sets no automation flags. The agent reads and clicks from a
  separate, private script context that pages cannot see or tamper with. The
  console is the exception: see below.
- It has its own profile, separate from your normal browsers: sign in there to
  the sites you want the agent to use, and the sign-ins stay. Every chat
  starts on a fresh page, so a new chat never carries on in the last chat's
  tab or its back / forward history, and a pane the agent opened for the
  last chat closes. The agent closes the pane when it no longer needs it, or
  when you ask it to (the same goes for the notes pane); a pane you are
  using stays open unless you ask. Settings > Privacy >
  "Wipe browser data" signs you out of every site and erases the profile's
  history, cache and site data.
- It blocks ads and trackers, also in front of videos. The rules come from the
  public lists that other blockers use (uBlock Origin's lists, EasyList and one
  for your language), and Mingent fetches them again by itself every few days.
  It reads them as lists: code in them is never run. Settings > Agent > Tools
  switches the blocker off, and the three dots of the browser do it for one
  site. When a site refuses to open because of it, Mingent lets that site
  through by itself.
- When a site answers with a bot check or blocks automated access, the agent
  is told what happened and what else it can try, and "verify you are human"
  checks get a few seconds to finish by themselves. CAPTCHAs are left to you:
  the agent stops and asks you to complete them. (Settings > Agent has an
  experimental switch that lets the agent try them itself, the way a person
  does: from what it sees, with clicks and typing, also when it meets one while
  it looks something up. Its screenshots then
  zoom in on the CAPTCHA, or add a zoomed picture of one that sits
  inside the page. It picks several picture tiles and Verify in one step,
  types the characters of a text CAPTCHA, and sees the CAPTCHA again after
  every click in it. After five answers that fail it hands the CAPTCHA to you;
  hCaptcha, whose puzzles have pages, gets ten, and Arkose, with its
  rounds, fifteen.)
- Give the agent a YouTube link and it reads the video's title, channel,
  date, description and transcript. Long pages and transcripts come in parts.
- Watching videos: a model that can see images can also watch a video, with
  nothing else installed. A video file on your PC comes back with frames of
  every shot and what is said in it. For a page with a video, such as a YouTube
  page, the agent opens it in the browser and gets nine moments spread over the
  video on one sheet, each with its time, or up to four moments it picks as full
  pictures, together with what is said there if the video has a transcript. It
  can do the same for a part of the video to look closer. The video is paused
  while it looks. It can't look at a live stream, at a video that sits inside a
  frame from another site (it opens the video's own page instead), or at
  protected films from streaming services.
- The agent's pointer, in your accent color, shows where it points, clicks,
  drags and scrolls in the browser. It shows in your screenshots and screen
  recordings, but not in the agent's own screenshots.
- "Sign in with..." and payment pop-ups open in their own small window with the
  address shown at the top. Links that open a new tab open in the same pane,
  the same way as a normal click. Messages, confirmations and "leave this page?"
  questions from pages appear as Mingent dialogs.
- A local .html preview can only load files from its own folder.
- Giving a file to a page: the agent can put a file from your PC into a
  page's file field, the way you would choose it in the page's file picker,
  for example to attach it to a form. Mingent asks you first and names the
  file and the site; Auto asks too, unless you switch off "Uploading,
  publishing and rewriting git history" in Settings > Safety, and it always
  asks once the chat has read web content. Files in sensitive places ask
  the way reading them does. The agent does not click file fields, because
  that opens a window only you can use. On pages that only make their file
  field at the moment you click their button, choose the file yourself.
- When the agent clicks by position in a screenshot, a click on a payment,
  account or verification button (also inside payment and CAPTCHA boxes from
  other sites) asks you first.
- Camera, microphone, location and notification requests: you get the normal
  Edge prompt when you are browsing; while the agent is in control they are
  refused automatically, just for that moment - the site can still ask you
  later. Downloads you start go to your Downloads folder as usual; downloads the
  agent starts (also ones that begin a moment after its click) go to the
  workspace's downloads folder. Manual mode asks before every download. Auto
  saves other files without asking; programs, scripts and archives ask first
  when "Downloading programs and archives in the browser" is on, or once the
  agent has read web content with the prompt-injection guard on, which is
  nearly always the case in the browser. Full auto doesn't ask.
- Google does not allow signing in to Google accounts from apps' built-in
  browsers (this applies to every app, not only Mingent). When a page sends
  you there, Mingent shows "Open in your browser" to continue in your normal
  browser.
- The console: "Console" in the browser's "..." menu (or Ctrl+Shift+J) opens
  it under the page. It shows the page's errors, warnings and logs, the code
  the agent ran there and what came back, and has a line where you can run
  JavaScript yourself. "Developer tools" in the same menu (or F12) opens
  Edge's full developer tools in their own window.
- The agent can read the console and run JavaScript in the page to look into
  a problem, for example an error on a page it built. After each browser step
  it is told about new errors on pages from this PC (files, localhost).
  Websites can notice when their console is read, and some turn such
  browsers away, so Mingent reads a website's console only once you or the
  agent ask for it, and only for that site.
- Running code in the console asks first in Manual mode, and in Auto mode while
  "Running code in the browser console" in Settings > Safety is on (switching
  it off shows a warning). On a website the question is red: code there can
  do anything you can do on that site while signed in. Full auto doesn't ask.
  In Auto, code that only reads the page doesn't ask, and neither does a
  page from a file on this PC that loads nothing from the web, unless the
  chat has read web content.
- The question says in plain words what the code does. Mingent reads the
  code itself and names what matters: reading or changing cookies and data
  the site stored in the browser, reading form fields or saved sign-ins,
  sending requests (and to which other site), sending messages to other
  windows or frames, changing the page, calling the page's own functions
  (by name) and leaving code running in the page. When the agent says what
  the code is for, that shows first and Mingent's own reading under it, so
  a description can't hide what the code does. When Mingent is unsure, it
  names more rather than less. It is still a reading, not a guarantee, and
  the code itself is shown below it.
- Mingent refuses console code that does what the other browser tools do -
  clicking, typing, key presses, scrolling, submitting forms, opening pages
  or windows - so those keep going through the checks for buy, password and
  account buttons. It also refuses code that hides what it runs (eval, code
  in strings, encoded text, calls through computed names), and on websites
  network requests, reading cookies, storage, saved sign-ins or form fields
  (also when the name is held in a variable, or picked from document, window
  or navigator by a computed name),
  code that reaches into a CAPTCHA, and any code while a CAPTCHA is showing:
  CAPTCHAs are only ever solved by looking at them and clicking or typing.
  Like the command checks, this reads the code: it catches the common
  cases, not every possible trick.
- Settings > Safety > "Let the agent run any code in the console", off until
  you switch it on (Mingent asks you to confirm), turns these refusals off,
  except the CAPTCHA ones: the agent's code can then click, type, submit forms,
  open pages and read what it needs, many steps at once, without the
  step-by-step view the other browser tools give. Whether Mingent asks before
  code runs still follows Manual, Auto and Full auto.


NOTES
-----
Notes is a complete text editor - handy for pasting answers from other AI
chats, or for looking at the files the agent works on.

- Tabs: open as many files as you like. Drag tabs to reorder them, middle-click
  to close, double-click the empty tab bar for a new tab.
- Each chat has its own notes: the tabs you open or the agent creates in a chat
  only show in that chat, and only that chat's agent can see them. Switching
  chats switches the tabs; a new chat starts with an empty note. A file open in
  two chats is the same tab in both, so changes never split. A temporary
  chat's notes close when you leave it or close Mingent (Mingent asks first if
  one has unsaved changes), and deleting a chat closes its notes. Until then
  their unsaved text is backed up like any other, so a crash doesn't lose it.
  Notes belong to the chat on screen: a chat working in the background
  changes the files on disk instead, and an open tab follows the change.
- The agent's files don't open in Notes by themselves: Notes stays the way
  you left it, and the chat shows each change and links to the file.
  Settings > Agent > "Show the files the agent writes" opens the files it
  creates or edits in tabs while it works, if you like to watch them.
- It remembers everything when you close it, like Windows 11 Notepad: all tabs,
  unsaved changes and untitled notes are back the next time you start it. Open
  tabs are also backed up every few seconds and written straight to the disk,
  so even a crash or power cut does not lose your text. If the list of open
  tabs is ever damaged, the backed-up text comes back as "Recovered" tabs.
- When a file changes on disk while you have unsaved edits, Mingent asks before
  reloading (Cancel is the default), and Ctrl+Z after a reload brings your
  edits back.
- Syntax highlighting for about 45 languages, chosen by file extension. Click
  the language name in the status bar to change it.
- Highlights the current line, matching brackets, every occurrence of the
  selected word, all search matches, and edited lines (orange bar = unsaved,
  green bar = saved).
- Find / replace (match case, whole word, "3 of 17" counter), go to line, word
  wrap, zoom, font choice - all in the "..." menu above the tabs.
- Keeps each file's encoding (UTF-8, UTF-8 with BOM, UTF-16, ANSI) and line
  endings (CRLF / LF), shown in the status bar and changeable with a click.
- Notices when another program changes an open file and reloads it (it asks
  first if you have unsaved changes in that tab).
- Files can open straight into Notes from Explorer: see OPEN FILES WITH
  MINGENT below.
- "Preview in the browser" (in the "..." menu) shows the HTML file you are
  editing.


LOOKS
-----
Dark with a green accent, and on Windows 11 a title bar and rounded menus that
match. Settings > General > Theme switches to Light, or to System to
follow Windows; Accent color > Windows uses the accent color you picked in
Windows. Windows high-contrast mode always takes over while it is on, and
"Animation effects" off in Windows turns off Mingent's small animations.

Settings > General > Reset puts every setting back to how Mingent comes. Your
chats, memory, API keys, instructions, models and offline mode stay.


OPEN FILES WITH MINGENT (optional)
----------------------------------
Settings > General > Files > "Show Mingent in Open with" > Add puts Mingent in
Explorer's "Open with" menu for text and code files (.txt, .md, .json, .log,
.py, .js, .html, .ps1 and more). Files you open that way appear in Notes, also
when Mingent is already running.

To open them with a double-click, press "Open Windows Settings" next to it and
pick Mingent for the file types you want: Windows lets only you, not apps,
change default apps. (Without Add you can still do it by hand: right-click a
file > Open with > Choose another app > More apps > "Look for another app on
this PC" > Mingent.exe > Always.)

Add writes a few per-user entries under HKEY_CURRENT_USER (Software\Classes,
Software\RegisteredApplications and Software\Mingent); Remove takes them out
again. If you move Mingent, the entries follow it the next time it starts.
With two copies of Mingent, they open the copy you added them from.


WHERE YOUR DATA IS
------------------
Everything Mingent keeps is in the folder it runs from, next to Mingent.exe:

  Files\                    what the agent saves when no other folder is
                            chosen (your files), with your skills in its
                            Skills folder
  Data\settings.ini         settings; API keys encrypted with Windows DPAPI:
                            other Windows accounts and copies of the folder
                            on other PCs can't read them, programs you run can
  Data\session.txt          the list of open Notes tabs
  Data\backup\              text of tabs with unsaved changes
  Data\chats\               your chats (the 200 most recent; temporary chats
                            are never written; archived chats are in
                            chats\archive)
  Data\memory.md            what the agent remembers about you (also shown
                            in Settings > Memory)
  Data\scheduled.json       your scheduled tasks
  Data\Browser\             the built-in browser's profile
  Data\Ad lists\            the lists of the ad blocker
  Data\Web\                 footage and music from the web while a film is made
  Data\engine\              the built-in engine, if you set it up
  Data\models\              models downloaded in the model library (or the
                            folder you picked in Settings > Models >
                            Model folder)
  Data\Sandbox\             temp and cache folders for sandboxed commands
  Data\Temp\                the agent's PowerShell commands while they run;
                            erased when each one ends
  Data\Updates\             a new version while it is being installed
  Data\connections.log      only with "Keep a connection log file"
  Data\error.log            only with "Keep an error log"
Nothing goes into the registry, except the Open with entries if you add them.
Folders inside Mingent's folder, such as Files, are saved as relative paths,
so a copy on another drive letter keeps its chats' folders and settings.

Move or copy it: close Mingent and copy the whole folder. A copy runs on its
own, with its own chats and settings, and two copies can run at the same time
(the "bring up Mingent" shortcut goes to the one that started first). Copy
the folder rather than moving a drive between PCs, so its files belong to
your account on the new PC. On another PC or Windows account, Windows can't
open the saved API keys, so Mingent asks you to add them again, and you sign
in to sites in the built-in browser again. Keep each copy in your own user
folder: Windows accounts sharing one folder would share its chats.

A few places don't suit it. Mingent won't start from Program Files or
another folder it can't write to, or straight from Desktop, Documents,
Downloads or a drive's top folder; put it in a folder of its own. In a folder
OneDrive syncs, OneDrive uploads the chats, browser data and models all the
time, so Mingent mentions it once. On a FAT32 drive, models over 4 GB don't
fit, and on exFAT and FAT32 the sandbox can't protect Mingent's data (see the
Sandbox notes above).

Uninstall: Settings > Privacy > "Erase everything" erases all of the above,
removes the Open with entries and then removes Mingent itself from its
folder; you choose whether the engine, the models and the Files folder go
too, and whatever you keep stays in the folder. Or delete the folder
yourself: remove Open with first if you added it.


PRIVACY
-------
- Mingent sends nothing about you anywhere: no account, no telemetry and no
  crash reports. Looking for a Mingent update asks GitHub for the list of
  releases and sends nothing about you; switch it off in Settings > General.
  With a local model your
  chats stay on your PC; only the web searches and pages the agent uses go
  out. The ad blocker fetches its lists, which tells their servers nothing but
  that somebody fetches them.
- Settings > Privacy > Offline mode: Mingent makes no internet connections -
  no cloud models, web search, web pages, update checks or downloads. Local
  models and pages on this PC or your local network keep working. The
  built-in browser restarts when you switch it, and while offline it only
  reaches this PC and your local network. The agent may not run commands
  that need the internet (downloads, package installs, git clone, fetch, pull
  and push, ssh, web addresses, tools like ping or nslookup aimed at the
  internet, file shares outside your network). These checks read the
  command, and offline mode is not a firewall: a program or script that goes
  online by itself still can.
- Settings > Privacy > Connections lists every internet address Mingent
  connected to since it started, and why, including where a download or page
  ended up after a redirect. For the built-in browser these are the pages it
  opened, not every file a page loads from other sites, and commands the
  agent runs make their own connections. The list is kept in memory; "Keep a
  connection log file" also writes it to connections.log, temporary chats
  included.
- No log files by default. "Keep an error log" writes error details to
  error.log, for a bug report.
- Settings > Privacy > "Erase everything" overwrites Mingent's chats, memory,
  API keys, browser data, logs, notes backups, settings and temporary files
  with random data, deletes them, removes its Open with entries, closes
  Mingent and removes its program files and folder. Files still in use are
  overwritten and deleted right after Mingent closes, and links to other
  folders are removed without following them. It asks about two more things:
  what the agent saved in the Files folder (erased unless you switch it off)
  and the engine and models (kept unless you switch them on; they are
  downloads, not your data). Files in your other folders stay, and so does
  anything else you put in Mingent's folder. A copy that runs from a git
  checkout keeps its program files.
- A chat that used Claude, OpenAI, Gemini or OpenRouter was also sent to
  that provider (through OpenRouter, also to the model's maker), which keeps
  its own copy under its own rules; deleting the chat here can't reach that.
  The same goes for a temporary chat, and for your voice when you dictate
  through OpenRouter.
- The built-in browser keeps its own history and sign-ins like any browser;
  deleting a chat does not sign you out of sites ("Wipe browser data" does).
- Like Edge, the built-in browser checks sites and downloads with Microsoft
  Defender SmartScreen, which can send the addresses it checks to Microsoft.
  "SmartScreen for Microsoft Edge" in Windows Security turns that off.
- SSDs move data around internally, so no program can promise a drive never
  kept an older copy of a file. Windows device encryption (BitLocker) protects
  that too.
- Windows itself keeps a few traces of any program you run, such as recent
  files in its Open and Save dialogs.


SECURITY / ATTACK SURFACE
-------------------------
- Uses only the .NET Framework that is part of Windows. Mingent itself has no
  third-party code: every line is in the "src" folder for you to read (one
  data file, src\voice\speech-detector.bin, holds the trained numbers of
  Silero VAD, MIT license). No
  automatic updates, telemetry, plugins, macros or scripting engine, and it
  never needs administrator rights. The optional engine is llama.cpp's own
  build and the browser is Microsoft's WebView2.
- Mingent itself connects only to: the model you chose (the built-in engine or
  LM Studio on 127.0.0.1, or api.anthropic.com / api.openai.com /
  generativelanguage.googleapis.com / openrouter.ai / your custom server), the
  providers you saved an API key for (to check the key and list their models),
  Google, Bing or DuckDuckGo when the agent searches, the pages it reads from
  the results, and other pages and YouTube videos it reads,
  Google Fonts and the free collections of pictures, music and sounds named
  above when it looks for some, the sites you or it open in the browser,
  huggingface.co and its download servers when you search or download models
  or set up dictation, openrouter.ai for the scores in the model browser,
  github.com and its download server when you set up, switch or update the
  engine or dictation, install a Mingent update or a picture first needs one of
  the three networks, OpenRouter's picture models when you allow a new picture,
  OpenRouter's speech models
  when you dictate through OpenRouter or when a film or recording needs a
  language that the voice or speech model on your PC doesn't know, and
  api.github.com when Mingent looks for an update for itself or the engine
  (when it starts and twice a day, unless you switched that off), or when you
  click "Check for updates". Notes itself makes no network connections.
  Settings > Privacy > Connections shows each one.
- The built-in engine is llama.cpp's server, pinned to one release and checked
  against SHA-256 checksums built into Mingent before it is unpacked (with
  protection against malicious archive paths). A newer release you choose to
  install is checked against the checksums GitHub lists for it. It listens
  only on 127.0.0.1, on a port it picks itself (Mingent connects only after
  the engine reports it), with a random key that changes every start, runs
  without its web UI, with network downloads disabled, and is stopped when
  Mingent closes.
- Commands the agent runs with run_command get no keyboard input and have
  Mingent's own rights, so start Mingent normally, not as administrator (it
  warns you if you do). Stop ends the command that is running. Commands
  started in the background, such as a local web server, keep running until
  the agent stops them or you close Mingent, which ends them and everything
  they started, except a Windows Terminal window (see above).
- The browser pane runs in its own profile. It cannot open local files, except
  an HTML page being previewed and the files in that page's folder. Mingent
  injects no scripts into web pages; the agent's page reading runs in an
  isolated script context through the browser's own debugging interface, which
  is not exposed on any network port.
- Pages, model cards and documents built to keep Mingent busy (with thousands
  of unclosed tags or comments, for example) can't stall it: turning them into
  text stops after a few seconds. A page or document then comes through as
  plain text without its layout, and a model card shows without its
  description.
- Desktop program control is limited to processes the agent started inside its
  own job objects, plus programs Windows started for one of its program-opening
  commands while that command ran (it asks before using those, also in Auto
  mode), and is refused outright for browsers, mail and chat apps,
  password managers, remote-access tools, system tools, and consoles and
  terminals it did not open itself. Terminal windows it opened are found by
  their window, not their process, because Windows Terminal runs all its
  windows in one process.
- Other direct Windows API calls: title bar colors, rounded menu
  corners, the "Animation effects" setting, checking which characters a font
  has (so math symbols never show up as boxes), telling Explorer that file types
  changed (only after you press Add or Remove), the IME window position,
  placeholder text, flashing the taskbar button when the agent needs you,
  sending deleted files to the Recycle Bin, and handing file names to an
  already open Mingent window (a local window message between programs of the
  same user).


REQUIREMENTS
------------
Windows 10 or Windows 11 (they include .NET Framework 4.8). PDF pages as
pictures, text recognition, the WebP, HEIC and AVIF formats and the networks
that cut out, fill in and enlarge use parts of Windows 10 and 11 that the build
finds on its own; on a PC without them, Mingent builds without those features.
For the browser: Microsoft Edge WebView2 Runtime (included in Windows 11 and
current Windows 10; free download from Microsoft otherwise).
For the agent: an OpenRouter account (free models work), an Anthropic / OpenAI
/ Gemini API key, the built-in engine (a graphics card with enough memory for
the model helps a lot), or LM Studio.


LICENSE AND YOUR OWN RISK
-------------------------
You may use Mingent for free, at home and at work, and change it for your own
use. You may use and sell what you make with it. Selling Mingent, using any
part of its code in another product or service, or publishing a changed version
needs a separate license: write to zenpositivez@gmail.com. The full terms are
in LICENSE. Versions up to 1.23.0 were released under the MIT license.

Mingent is provided "as is", without warranty of any kind, and the authors are
not liable for any damage or loss that comes from using it.

An AI agent makes mistakes. It can delete or change the wrong files, run
commands that do harm, send things to websites and act on sites where you are
signed in, and a web page can try to trick it. You decide what it may do, and
you are responsible for what it does on your PC and your accounts. Keep
backups, use Manual mode for anything you can't undo, check its work, and follow
the terms of the model providers and websites you use with it.
