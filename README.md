<h1><picture><source media="(prefers-color-scheme: dark)" srcset=".github/mingent-dark.svg"><img src=".github/mingent.svg" alt="Mingent" width="286" height="96"></picture></h1>

An AI agent for Windows that can run on models on your own PC. You build it yourself from the source in this repository, with the C# compiler that comes with Windows.

It works in your files, runs commands, searches the web and has its own browser, and you can follow every step. Everything it changes in your files can be undone.

It designs parts for your 3D printer: it calculates how much a part holds, tries out whether lids and hinges move, and tells you when something won't print. Shelves, boxes and birdhouses it builds from boards, from sheets for a laser cutter and from parts you buy, with a cut list, a shopping list and a picture of every step.

It works with numbers. It finds what is wrong with a table before it uses it, checks the formulas of a workbook, tests whether a difference is real or chance, and puts charts into its answer that show their values when you point at them.

Websites, app screens, posters, slides and documents go through a design tool of their own. It finds real photographs and typefaces, looks at the result on a phone and a desktop, and has a second designer and a copy editor go over it.

Letters, invoices, contracts, CVs, reports and forms are laid out for paper and saved as PDF, Word or PowerPoint. The text, tables, charts and fields in them can be changed afterwards. It also works in files you already have: it answers a contract with tracked changes and comments, replaces an amount in a PDF in the same typeface, puts your signature on it, and blacks out names so that they are really gone. You can look at Word and PowerPoint files without Office.

It repairs photos: light and colours, a crooked horizon, a stranger in the background. It cuts people and things out with their hair, makes small pictures bigger, turns the photo of a receipt into a clean PDF, and covers names on a screenshot. You hold a button to compare with the original. All of that is worked out on your PC, with three trained networks that are fetched once.

It edits video too. It watches your recordings, cuts them by what is said, films the scenes it designs itself, and adds captions, music and recorded sounds. Small jobs take one sentence: cut an hour of video in seconds, make it small enough for Discord, or turn a moment into a GIF. Nothing has to be installed for that.

You can talk to it. It writes down what you say, also names it has learned from you, reads its answers aloud and has a voice mode for whole conversations. All of that can run on your own PC.

## Models

Mingent downloads open models and runs them on your PC with llama.cpp, offline if you like. Claude, OpenAI, Gemini and OpenRouter work with your own key. There is also an experimental way to use the models of your Gemini account without a key, through a small helper extension in your own browser.

## Security

Many agents bring hundreds of packages with them, and an attacker only needs to get into one. Mingent has none. It updates only when you click Check for updates, and only to a release signed with two keys: one sits in the developer's TPM chip, the other is a security key that somebody has to touch.

In Manual mode it asks before it runs a command or opens a website. In Auto mode it still asks before it installs software, unless you switch that off. The settings show every internet address it connects to, and there is an offline mode and a button that erases everything it stored.

## Get it

1. Download the zip from the [latest release](https://github.com/zenpositive/Mingent/releases/latest) and compare its SHA-256 with the one listed there.
2. Extract it and double-click `Build-Mingent.bat`.
3. Start `Mingent.exe`.

It needs Windows 10 or 11. `README.txt` explains the rest, and [Issues](https://github.com/zenpositive/Mingent/issues) is the place for problems.

## Changing it

It's plain C#, so you can ask any AI to add what you need and build again. `AGENTS.md` tells it the rules.

## License

Mingent is free to use, at home and at work, and you can change it for your own use. You may use and sell what you make with it.

Selling Mingent, using any part of its code in another product or service, or publishing a changed version needs a separate license. To ask for one, write to zenpositivez@gmail.com. The full terms are in [LICENSE](LICENSE). Versions up to 1.23.0 were released under the MIT license.

There is no warranty. An AI agent can delete files, run commands and act on websites. Use Manual mode for anything you can't undo.
