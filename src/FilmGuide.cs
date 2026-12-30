using System.Collections.Generic;

namespace MinGent
{
    static class FilmGuide
    {
        public const string Title = "Film guide";

        static readonly System.Text.RegularExpressions.Regex Teaches = new System.Text.RegularExpressions.Regex(@"\b(explain\w*|explainer|how [\w ]{2,40} works?|why [\w ]{2,40}|teach\w*|lesson|tutorial|educational|infographic|what is|selitt?\w*|selosta\w*|miten|miksi|opetus\w*|opettaa|erkl\u00e4r\w*|wie funktioniert|warum|explicar?|expliqu\w*|f\u00f6rklara\w*)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static string All(ToolContext ctx, string brief)
        {
            bool teach = Teaches.IsMatch(brief ?? "");
            return Title + "\n\n" + Text + (teach ? "\n\n" + Explained : "") + "\n\n" + Pages + "\n\n" + Ways(ctx);
        }

        public static string For(ToolContext ctx, string brief)
        {
            if (!DesignGuide.Said(ctx, Title + "\n")) return All(ctx, brief);
            return "You have the film guide above. Decide this film's own story first, then how it looks and sounds." + (Teaches.IsMatch(brief ?? "") && !DesignGuide.Said(ctx, "When something is explained\n") ? "\n\n" + Explained : "");
        }

        public static string Late(ToolContext ctx)
        {
            return DesignGuide.Said(ctx, Title + "\n") || ctx.Cfg.ContextTokens < 16000 ? "" : "\n\nYou haven't read the film guide in this chat, so here it is. Keep what is good in your film, put the rest right with it, and send it again.\n\n" + All(ctx, ctx.Session.DesignBrief ?? "");
        }

        const string Text = @"What decides, in this order: what the user asked for; what they gave you and the look they already have; then your own judgement. You are the director and the editor. Mingent fetches, cuts, films and mixes what you plan, exact to the frame. What stands here is experience, not a recipe: where you see a better way to make this film, take it.

What people expect
- A film is moving pictures with sound, cut together. People want to see the thing itself in motion: the game being played, the machine running, the place with people in it, the hands at work. Still pictures, cards with words, lists and charts one after another are a slide show, and nobody who says video asked for that. A still is one short shot among moving ones, where it is the best there is.
- The material can come from anywhere: what the user has, the web, the screen, a page you animate yourself. web_search with show: videos or pictures lists what there is, several searches at once, and every path also takes an address or its web: number (a video file, or any page a video plays on). What is best for this film is your choice. Look at more than you use: 40 seconds want some 15 to 30 shots out of several videos, so that it is a film of your own and not a shorter copy of somebody's.
- A film about one particular thing (a game, a product, a band, a town, an army) shows exactly that, from the first second. Something similar makes the wrong film.
- Photos and recordings from somebody's own life (a trip, a party, a birthday) are all wanted: every one is in the film, in the order they were taken, unless the user says to choose.

Look, then decide
- Look at every recording before you plan (edit_media with path or paths): you see each shot with its time, and read what is said. Note the best moments with their times: what moves and where to, how close, what light. The strongest opens the film, the second strongest ends it. Shots with somebody else's logo, captions, menus or a cursor stay out, or are cropped (crop, zoom with focus). Take whole shots: in after a cut, out before the next.
- Say the film in one sentence: who watches it, and what they feel, know or want at the end. One film, one thought. Think of three ways to tell it that are really different, and keep the one that would be wrong for any other subject.
- A reel, a short or an ad: 15 to 35 seconds. A trailer or a launch: 45 to 90. Something explained: as long as the thought needs. Shorter is nearly always better. Reels, shorts and stories are upright (vertical), YouTube, a website and a big screen wide.

How it is built
- Sound first. The music sets the mood, the speed and the chapters, so choose it before you cut and look into it (path) for its beat, its quiet place and the moment it breaks open. The strongest picture lands there. Match how much happens in the picture to how much happens in the music.
- A trailer, a teaser, a highlight reel, a hype edit: open in the middle of the strongest action, or with one strange quiet picture. Then slow down: where are we, what is this. Then climb: shots get shorter and closer, places and things keep changing, up to the loudest moment. Stop there, half a second of nothing, then the name over a last picture, perhaps one more short shot after it. If everything is loud, nothing is. Words: at most three or four cards of one to four words, over the picture; without any it is often better.
- A place, an event, a person, a trade: its own day or its own work, from wide to close, with its real sounds; one sentence somebody really says can carry it.
- A program or a web app is shown in use, never an invented one: recordings of it, or the page itself with a script that uses it (see below).
- Speech is cut by what is said (said: ""first words ... last words""): the good sentence, without run-up, second try and pauses (cut_pauses). Other pictures lie over the voice while it goes on (over): what is spoken of is seen at that moment. The face stays for the first sentence and for what is personal.

The cut
- The first second is the thing itself in the middle of what it does, clear without sound. No logo, title card, black, greeting or empty desktop before it.
- A shot ends when it has been understood: often 1 to 3 seconds, under one second near the peak, long where there is something to watch. Lengths differ clearly; several of the same length in a row are a slide show too.
- Cut inside a movement and into the next one. What matters next lies where the eye already is. Change the distance: wide, close, closer. Two similar shots in a row look like a mistake.
- Nearly every change is a plain cut. A fade says that time has passed, dip closes a chapter. No crossfade between faces.
- The sound may come a little before its picture (lead) or go on under the next one (lag): that makes a cut feel smooth.
- Recordings from different places are made to look alike: look auto brings light and colour together, then at most one small push in the same direction for all. Black bars go (crop: bars).
- A shaky one is steadied, a dark or noisy one repaired (retouch) all alike. Slow motion needs 50 pictures a second or more. A screen recording goes closer (zooms) where something small is clicked, in between the whole window is seen.

Your own scenes
- Where something has to be compared, counted, explained or shown on a map, animate a page of your own: one big world through which the camera moves, not a new card for every sentence. Recordings can play inside it, and a see-through page can lie over a recording (page in the clip): a line that points at something, a figure that lands with the words.
- Things stay the same things: the dot on the map grows into the picture, the number turns into its bar. What changes has a cause on the screen, and one thing leads the eye at a time.
- Moves take 0.3 to 0.6 seconds with a long soft end (expo.out, power3.out), a camera across a page 0.8 to 1.4 (power3.inOut). The next begins when the last is half done. What is to be read stands still while something else goes on living. Most words simply stand there with the cut; when one comes in, it comes from somewhere: out of a mask, from behind the thing it belongs to.

How it looks
- The picture decides the colours, and it stays whole and bright: no film of colour over it, no cream, beige, sand, ochre or brown for grounds, lines or words, no black with a tint, no haze, no glow. A ground of your own is white, a real black (#0c0c0d) or one clear full colour the subject stands out from; beside it one strong accent of the subject, or none.
- Words are real white or real black, in a calm part of the picture, never in a box: the picture gets darker towards that side, or they go elsewhere. One type family, or two with clear jobs, chosen for the subject and given in fonts. Not Inter, Roboto, Arial, Poppins, Montserrat, Space Grotesk, Playfair Display, Instrument Serif or Geist.
- It is seen on a phone: few things, big, sizes far apart. The one thing that matters is huge, the rest small and little, starting on one line at the left. At most six words at once, 6 to 14 % of the shorter side tall, for half a second plus 0.3 seconds a word. Everything is said once.
- What everybody knows from life is seen as it really looks. Code draws flat surfaces, maps, charts, diagrams, icons and interfaces, never people, animals, food, vehicles, weapons, tools, skies, suns with clouds, landscapes or houses.
- Captions and the buttons of the apps need room: in your pages var(--low), var(--high) and var(--side) are what stays free of words.

Voice and sound
- The sound of the recordings comes first, then music, then single effects. No silent holes: the sound of the clip before goes on (lag), or a recorded one is laid under it (sounds with find). A moment of silence before the most important picture is stronger than any effect.
- Effects are real recordings, one for one cause, and land with the picture: the door, the click, the shot. Never made by a computer, no whoosh on every cut. Read which recording was found; if its name is something else, ask in other words or leave it out.
- A voice (say) only if the film needs one; a real person in a recording is better. It is written for the ear: short sentences, one thought at a time, about three words a second in English, two in Finnish or German. It doesn't read out what stands on the screen. Numbers are written as figures (1.2 metres, 62 €). An empty line is a rest of a second. voice says who speaks in a few words (an older woman; a young man), tone what a director would tell them (calm and close; dry, a little amused).
- Many people watch without sound: captions auto when somebody speaks.
- The end is the result or the strongest picture left, held for one or two seconds, with the name, the place or the date over it if people need them. No empty card, no list of everything.

Signs of a generated film. Leave them out unless the user asks for them
- A slide show: stills with slow zooms and a title over each, centred headlines that fade in one after another, lists of features, three cards, a logo at the end.
- One coloured word in a headline, labels in pills, the same entrance, length and layout everywhere, text after text fading in from below.
- Glows, particles, light leaks, gradients, grid floors, glass panels, floating shapes that mean nothing. Drawings of people, vehicles or landscapes. Pictures a machine made: waxy light, details that make no sense.
- Yellow captions that jump word by word, emoji, a whoosh on every cut, synthetic effects, epic music for an everyday thing.
- Shots that only match a word in the text, one even voice from the first to the last second.
- Words that only sound good: Introducing, Meet, Say goodbye to, Reimagined, not just X but Y, a setup with a twist after it. Say what it is, what it does, how much, where.
- Invented customers, figures, ratings or quotations.

How it goes
1. Find and look at the material, and at the music. 2. Send all clips: you get a storyboard, what was measured and what a second editor says. 3. Put it right by sending only output and the clips that change ({clip: 3, ...}). 4. Film it with draft: false. 5. Your answer says in two or three sentences what it is and where, and what you would still need from the user. The checks, the second editor, the length and the list of scenes stay out of it.";

        const string Explained = @"When something is explained
- It begins with the thing itself as people know it from life, in motion if it moves, and the question in one short sentence. It ends with the same picture, which people now understand.
- In between there is one drawing, one page that lasts for the whole explanation, with all the words in its say. It starts with the one thing that is spoken of first, and each sentence adds or changes exactly one thing in it, at the moment it is said (film.cue). What was there stays there, with one meaning, one colour and one place from the first second to the last.
- The drawing is the real thing cut open and seen from close, so that two to four areas of full colour reach the edges of the picture: the earth below, the air above it, black space above that; the wall, the pipe in it, the water in the pipe. A few thin lines and small signs on white are a slide. On these areas lie the plain shapes that act: thick lines, discs, points, arrows. Labels stand at the thing itself, short and few.
- The distance changes: the whole, the small cause from so close that it fills the picture, the whole again. No composition stays longer than about eight seconds, and when the big effect is spoken of the whole picture takes part in it.
- The sizes are true where it matters, and one real figure stands beside them. Check the facts first: what comes from where, what hits what, in which order. Two cases are the same drawing in which only the one thing that matters is different.
- What can be counted can be shown itself: 40 loaves are 40 loaves (film.pile with one thing cut out of its photograph), beginning with one alone, so close that it fills the picture. Otherwise the chart is the picture itself, its bars come up from the lower edge and share the full width. What is compared belongs to the same moment.";

        const string Heading = "How clips are written";

        const string Clips = @"- a recording: {path, from, to}; path is a file, an address on the web (a video file, or a page a video plays on) or a web: number from web_search. Or {path, said: ""first words ... last words""} to cut by what is said. Also speed (0.5 slow, 2 fast), zoom (1.3, or [1, 1.2] for a slow move) with focus ([x, y] in percent; faces are found by themselves), turn (90, 180 or 270 clockwise), mirror, crop ([left, top, width, height] in percent, or bars for black bars), fit (cover fills the film's shape, blur shows all of the recording over a blurred copy of it, contain shows all of it on black), look (auto, or {light, contrast, colour, warmth} from -1 to 1), volume, mute, fade_in, fade_out, clean (takes noise out), lead and lag (seconds its sound starts before or lasts after its picture), text and line on it, name and line for who is speaking (a small name tag), page (your own see-through page on top of it), over: [{path or image, said or at, seconds}] (other pictures while it goes on speaking; sync: true for a second camera of the same moment, lined up by the sound).
  It can also have hide (faces, or [{at: ""0:04"", box: [left, top, width, height]}] in percent for a number plate or a name: blurred and followed), retouch (what the image tool does to a photo, the same over the whole clip so that nothing flickers: [""auto"", ""shadows 30"", ""denoise 45"", ""sharpen 40"", ""remove 72% 8% 12% 10%""], or {at: ""0:04"", changes: [...]} with the moment the box was measured at. remove takes out what stands still in the scene, like a sign, a cable or a stain on the wall, also when the camera moves), steady (calms a shaky recording), follow (faces, or such a box: the picture stays with it, for an upright film), zooms ([{at, seconds, zoom, focus}]: closer to one place and back, for screen recordings; at 0 begins close, and one that lasts to the end stays close), backwards, hold (seconds its last picture stands still), key (green or blue: the screen behind the person goes; beside something in a corner the person is cut to size without crop) with behind (picture, recording or colour), sound (another recording of the same moment, like from a microphone; it is lined up by itself), bleep ([""word""], *** in the captions), disguise (a lower voice nobody recognises), beside ([{path, from, place}]: another recording at the same time. place left, right, above or below shares the picture, a corner like ""bottom right"" lays it small on top, with size and shape: circle. sync: true lines two cameras up by their sound).
- your own scene: {page: ""scene.html"", seconds}, an HTML page you design and animate yourself, with recordings inside it if you like. Or {page: ""app.html"", script: ""tour.js"", seconds}: a page or web app that exists, used by your script.
- a picture: {image: a file, an address or a web: number}, or {photo: ""hands kneading bread dough""} and Mingent finds and chooses one; also inside over. One picture of a recording can go through the image tool first (path recording.mp4@0:12.5): for a thumbnail, a freeze frame or a still between two clips.
- {frames: folder, fps}: a folder of pictures as a timelapse. Ready slides, for when the user wants slides: {text}, {number, text}, {items}, {values}, {image, text}, {image, spots}, {image, second}.
Every clip can have say (words a voice speaks; {say} alone with .mp3 or .m4a as output is a spoken text) and enter (cut, fade, dip, up, side).";

        const string Rest = @"- sounds: name is one of NAMES; find is plain English for any other sound; path is a file or an address. at counts from the start of the film, with clip from the start of that clip.
- music: {find} or {path}, a file or an address, with from where it should begin. Clips without a fixed length change on its beat. voice and tone can also stand in a single clip that has say; the voice is chosen within what the user picked under Settings > Voice.
- captions in another language: write an .srt file with the times of the sentences and give its path. size vertical is 1080 x 1920.";

        public static string Ways(ToolContext ctx)
        {
            return DesignGuide.Said(ctx, Heading + "\n") ? "You have the list of what a clip can have above." : Heading + "\n" + Clips + "\n" + Rest.Replace("NAMES", FilmSounds.Names);
        }

        const string Pages = @"Your own pages: one HTML file each, as big as the film (1920 x 1080, 1080 x 1920 px ...), nothing scrolls. Time is moved picture by picture, so CSS animations, requestAnimationFrame and timelines written for gsap run exactly too. For everything else there is film; times are seconds from the start of the scene:
film.from("".needle"", {rotate: -60, duration: .8, ease: ""back.out(1.4)""}, 1.2), and film.to, film.fromTo, film.set (the time as the last value or as at: 1.2 inside) with x, y, scale, rotate, opacity, blur, clipPath, colours and any other CSS. const t = film.timeline(); t.from(""h1"", {...}).to("".a"", {...}, ""-=.2"").to("".b"", {...}, ""<"")
film.from(film.split(""h1"", ""words"", {mask: true}), {yPercent: 110, stagger: .05}, .3) lets the words (or letters, lines) of a text rise out of a mask; film.set("".year"", {opacity: 1, at: 2}) lets something stand there with the cut.
film.view(""#world"", "".kitchen"", {at: 3, duration: 1.1, fill: .8}) flies the camera to a part of a page that may be much bigger than the screen, ""all"" back to the whole. It never shows what lies beyond the page, and labels that the edge would cut go by themselves: what is spoken of lies inside the part with its label.
film.move("".card"", "".slot"", {at: 2}) takes a thing to the place of another. film.draw(""path"", {at: 1}) draws lines. film.flow(""#pipe"", {at: 1, until: 6, colour: [""#1F6FD6"", ""#5AA7F2""], size: 26, spread: 90, speed: 320}) lets dots travel along a line of an svg, evenly and without a jump: water, air, heat, current, parcels, people. dash: 40 makes rays of them, gap is the way from one to the next. The line itself is best invisible or pale, else the dots only make it lumpy. film.count("".sum"", ""12,480 km"", {at: 1}). film.type(""#search"", ""oat milk"", {at: 1}).
The whole film as one world, for example: <div id=""world"" style=""position: absolute; width: 5760px; height: 2160px""> with what is drawn in it, then film.view(""#world"", ""#loaf"", {at: 0, duration: 0}); film.view(""#world"", ""#bubble"", {at: film.cue(""tiny bubbles"") - .4, duration: 1.2, fill: .9}) to go so close that one bubble fills the picture; film.draw(""#skin"", {at: film.cue(""stretches"")}); film.view(""#world"", ""#oven"", {at: film.cue(""heat"") - .4, duration: 1.2}).
const p = film.pointer(); p.to(""#save"", {at: 1}); p.click(1.7, ""#save""): a mouse, with its sound, that really clicks. film.at(3, () => ...) runs your code at that time.
A page or web app that exists is not copied: {page: ""its file"", script: ""tour.js"", seconds: 9} opens it as it is and runs your script inside it, with film to click and type (film.type puts text into real fields). The camera goes where the mouse goes, close enough to read; to lead it yourself use film.view(""body"", "".sidebar"", {at: 2}), a tall part then scrolls by slowly. It never leaves the page and never hides what is clicked. Captions stand below, where the program fades out. It is laid out 1280 wide in a wide film and 412 wide in an upright one, and enlarged to fill the picture; width changes that.
film.cue(""three colours"") is the second in which these words are said, film.beat(4) a beat of the music counted from 0, film.sound(""latch"", 2.1) a recorded sound at that moment. film.seconds, film.width, film.height, film.upright. film.frame(t => ...) for your own drawing on a canvas.
<img data-photo=""hands kneading bread dough""> is a photograph of that, found and chosen for you; src also takes an address. With data-cut it is one thing alone, cut out along its outline, to lie, stand or fly on your own ground: <img id=""loaf"" data-photo=""one loaf of bread"" data-cut>.
film.pile(""#pile"", ""#loaf"", [[0, 1], [1.5, 40], [5, 110], [9, 520]], {label: ""#n""}) lets real things fall into the box #pile, exactly as many as the number says: one stands there at 0, from 1.5 on 39 more fall in, from 9 on there are 520. All of them are in the picture at every moment, as big as they fit: it goes back by itself, so put no scale and no film.view on it. The figure in #n counts along. The box is as wide as the picture and reaches from where they stand up to the words. Piles that are compared get boxes of the same size and the same most: 520. They lie the way they fell, and that is what makes them real. duration is the time one step takes, a smaller number takes some away again. Up to 1500 things are really shown one by one; only for more than that each: 10 lets one stand for ten.
<video src=""pour.mp4"" data-from=""12.5"" data-at=""1"" data-speed="".5"" muted></video> is a recording inside the page; lay it out like a picture. src also takes an address.
Fast moves are blurred by themselves the way a camera does it. The typefaces given in fonts are there in every page.";

        public static string Idea()
        {
            return @"Plan this film in at most 260 words, so that an editor can make it out of recordings found on the web or given by the user, and pages of its own only where nothing can be filmed. Think first of three ways to tell it that are really different and keep the one that would be wrong for any other subject. Keep the others to yourself. Say:
- for whom it is, and what they feel, know or want at the end, in one sentence; how long, upright or wide
- what holds it together, in one sentence
- the music in two or three plain English words, and how it is built: where it is quiet, where it breaks open, what is seen there
- the shots in order, in groups of a few seconds each: what moves in them and how close, how long each stays, what is heard. The first second shows the thing itself in the middle of what it does, the lengths differ clearly, the last shot is the strongest one left. If the film is about one particular game, program, product, place or band, every shot shows exactly that one
- what to search for: four to eight short searches in English (or in the language of the subject) that bring up videos with these shots, each for another kind of shot
- the words on screen, if any: at most four times one to four words, never pieces joined by dots or dashes; the typeface for them, the entry of this list that fits best: " + DesignGuide.AllFaces() + @"
- if somebody speaks, who (a woman or a man, of what character) and in what tone; at most three single sounds, each with its cause
- the one moment people would show others
Moving recordings carry the film. No cards with text one after another, no still pictures with a title over them, no lists. Only if the customer wants something explained, compared or counted: what the camera can't show is one page of its own design that goes on through the whole explanation, in which each sentence changes one thing; then say which two to four areas of full colour fill it, each as hex. What everyone knows from life is never drawn: no people, vehicles, animals, suns, clouds, trees, houses.
The user's own words, recordings and look come first. Invent no facts, customers or figures. No glow, no particles, no gradients, never cream, beige or brown. No introduction, no alternatives.";
        }

        public const string Ask = @"What has to change before it is filmed? At most five points, the worst first, each with the clip, what is wrong and the smallest change that puts it right. What counts, in this order:
1. It is a slide show: still pictures or cards with words one after another, where recordings of the subject in motion belong. Say which clips go and what should be seen moving there instead. A film somebody asked to be made of their photos, or of slides, is fine.
2. The first second gives no reason to stay: a logo, a title, an empty screen, or something nobody understands without sound.
3. A shot shows another thing than the film is about (another game, another product, another country), somebody else's logo, captions, menus or a cursor, or two shots of one recording look alike. Name the clip.
4. Something is drawn in code that people know from life: a person or a stick figure, an animal, a sun with rays, a cloud, a tree, a house, a vehicle, food. Name each one and what is seen there instead.
5. Something looks broken or careless: words on a busy place, cut off, too small, over a face or over other words; a crop that cuts off the subject; black bars; an empty picture; recordings whose light and colour don't belong together, or one that is plainly too dark or noisy (retouch).
6. It doesn't build: the same length or the same distance all the way through, everything loud or everything calm, the best picture in the middle and nothing at the end. Say which shots change places, get shorter or get longer.
7. It can't be followed: what it is about, or the picture doesn't show what is said at that moment.
8. It feels generated: centred titles one after another, the same layout everywhere, an end that is only a logo or a card with text instead of the last shot.
9. It drags: a scene that goes on after it has been understood, or two that say the same. Say what goes. Where somebody speaks for longer than about five seconds, other recordings belong over the voice while it goes on (over): say which one over which words.
If the plan had a best moment and it is gone, say how it comes back in.
Words over a picture never get a box or a bar behind them: they go to a calm part of it, get bigger, or the picture itself gets darker towards that side. You see still pictures of a moving film, so say nothing about movement or sound; a moment in the middle of a movement may look half finished. In a film about somebody's own life every photo and recording they gave stays in. Other colours, other typefaces, more decoration and another story are not your job. If it is good, answer only: Good as it is.";
    }
}
