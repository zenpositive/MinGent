using System;

namespace MinGent
{
    static class PhotoGuide
    {
        public const string Title = "How the best retouchers work";

        const string Craft = @"Their work can't be seen. People say what a good photograph, never what good editing. So they decide first, do little, and compare with the original all the time.

Look before you touch anything
- What is this picture about, in one word? Who will see it, how big, for how long? A shop picture has to be true, a holiday picture has to feel like the day did, a portrait has to look like that person on a good day, a document has to be readable.
- What pulls the eye away from it? The eye goes to faces and writing first, then to the brightest spot, the sharpest edge, the strongest colour, and to anything cut by the border. Go once round the edges of the picture: that is where the rubbish lies.
- What did the light do that day? Keep it. Evening stays warm, snow stays a little blue, a night stays dark. Only a colour that nobody saw is a cast.
Image without output shows the picture and measures it: light, cast, tilt, noise, sharpness, faces. The measured values are facts, what to do about them is your decision.

The order, because every step builds on the one before
1. Crop and level. Half of all photographs are finished after this. Closer than feels right, room in front of a look or a movement, no cut through joints, fingers or the tip of a thing. A horizon is level, walls stand upright.
2. Light: exposure for the thing the picture is about, then highlights and shadows, then a real black and a real white. Contrast last.
3. White balance, best by a spot that was grey or white. Then colour, one at a time: a sky that is too loud is turned down, not the whole picture.
4. Areas. Leading the eye is mostly done on the rest: the surroundings a little darker, calmer or softer, the subject only a touch brighter. Two small changes on two areas beat one strong change on everything.
5. Taking out what doesn't belong: a bin, a cable, a stranger, a date stamp, spots on a lens. Things that belong to the place stay. The thing and its shadow go together.
6. Noise, then enlarging if it has to be bigger, then sharpness for the size it is seen in, always last. For print count 250 to 300 pixels per inch: 20 cm wide is enlarge 2000 to 2400. An enlarged photo stays a small photo: fine texture far away (leaves, a distant town) won't become real detail, so leave the sharpening small and don't enlarge more than needed.

How much? Set what you think is right, look, and take a third of it back. Exposure up to 1, the others mostly between 10 and 35. If you need more than 60 of something, an earlier step is wrong.

What gives an edit away
- Shadows as light as the light (the HDR look), grey where white was, black without any detail
- A bright line along roofs, hills and heads: too much clarity, sharpening, or a mask with a hard edge
- Skin like plastic. Texture and clarity on faces stay between -15 and 10. Spots of the day may go; moles, scars, wrinkles and the shape of a face or body are the person and stay, unless they themselves asked for it
- Grass and sky in colours no plant and no weather has, orange faces, teeth and eyes whiter than paper
- Cut-out things that float: no shadow where they touch the ground, light from the other side, sharper or cleaner than the place they stand in, wrong size for their distance, seen from another height
- The same strong recipe on every picture of a set

By job
- Things for sale. The thing fills about 85 % of the frame, the same size, place and light in every picture of the set, on plain white (#ffffff) with its own shadow or a soft one under it. Straighten it, take dust and fluff away. Its colour, its wear and its faults are the truth and stay: somebody pays for it. cutout, shadow, frame 2000 2000 85, background white; the first picture of a shop is usually wanted like that, the next ones show it in use.
- People. Eyes sharp and the brightest calm place of the face, background quieter than the face, both shoulders or none. For an application: head and shoulders, some air above the hair, no effects, and either the photo's own ground blurred and paler (background blur 45, then on background: saturation -25) or a plain soft grey (background #cdd2d6; near white shows every loose hair). headshot 4:5 45 12. For a passport or an identity card there are official rules, and changing the face or the background is not allowed: only light, crop and size, and tell the user that the office decides. Finland wants 500 x 653 pixels, JPEG, 445 to 500 pixels from chin to crown, 56 to 84 above it: headshot 500:653 72 11, then resize 500 653.
- Holidays and family. Keep the mood. Strangers out, the horizon level, shadows up until faces can be seen, a little warmth.
- Rooms and houses. Upright walls (upright), light even but not flat, windows with something to see in them. Cables and washing-up may go; cracks, damp and the neighbour's house may not, if somebody is going to rent or buy it.
- Food. Bright, a little warm, sharp at the front, plate not cut in two places. Greens fresh, not neon.
- Old photographs. First copy as it is. Then clean, auto (it finds the faded colours), a little noise removal, scratches one by one with remove line. Grain and a warm paper tone may stay, they are its age. Faces only get what is still there.
- Black and white. Choose it when form and light carry the picture, never to save bad colour. grayscale with colours: a dark sky with blue -40, clear skin with orange 25.
- Several pictures of one day. Get one right, then give the others its look with match, or the same changes in one call for the whole folder.
- Screenshots for instructions. Crop to the window or the part it is about, one thing marked in each picture, numbers in the order of the steps, an arrow that starts in empty space and ends just before the thing. Hide names, addresses and numbers with hide: solid colour, never blur, because blurred writing can be read again. Look at the result before it goes out.
- One picture out of a recording: path clip.mp4@0:12.5. Look at two or three moments close together and take the one with open eyes in which nothing is smeared. A frame is softer and noisier than a photo: denoise, then light, then sharpen.
- Paper. scan finds the page, flattens it, evens the light; several photographs become one PDF. Give text with it, the lines as you read them in the picture, so that a search finds the right words; amounts and names have to be right.

New pictures. What never existed (an illustration, a mood, a cover, an icon) comes from make_picture. Models draw the average of everything, and that is what people recognise as made by a machine: the subject in the middle, a warm glow from behind, blur around it, everything clean and new, skin like wax. So ask for one particular thing: a real kind of picture (a snapshot on colour film in flat noon light, a two-colour linocut, a flat icon of two shapes), a place and an hour, an unusual but plain point of view, wear and accident, few colours, and say what must not be there. No words in it, no known characters or brands, nobody who exists. An icon is one simple shape people know at 16 pixels, not a letter. A real place, person, product or event is shown by a real photograph: the user's own, or a free one from the design tool's pictures. An answer tells the user when something was taken out or added that somebody could take for real.";

        public const string Changes = @"Every change there is, for changes in the order they run. Places are X Y WIDTH HEIGHT, in pixels or percent (62% 40% 12% 50%). Strengths go from -100 to 100 unless it says otherwise.

Shape
straighten [DEGREES]  levels it by its own lines, or by hand (above 0 clockwise), and crops the corners away
upright [N]  puts leaning walls upright
crop X Y WIDTH HEIGHT  or  crop 4:5 [faces|subject|center|top|bottom|left|right|X Y]
headshot WIDTH:HEIGHT [HEAD [GAP]]  a portrait measured by the head: how much of the height goes from chin to crown (60), the space above it (12)
corners X1 Y1 X2 Y2 X3 Y3 X4 Y4  a sign, a screen or a picture on a wall seen from straight ahead (top left, top right, bottom right, bottom left)
resize W H, fit W H, cover W H, scale 0.5, rotate DEGREES, flip h|v, trim, pad PIXELS COLOR, canvas W H COLOR, round RADIUS
enlarge 2  or  enlarge 3000 (long side)  makes a small picture bigger and adds detail; takes visible noise out first. Only once, before sharpen

Light and colour
auto [STRENGTH] [light|colour]  finds these by itself and says which values it took: a start to go on from, not the end
exposure 0.5 (in stops), contrast, highlights, shadows, whites, blacks, clarity, texture, dehaze, vignette, grain
levels BLACK WHITE (0 to 100)  for flat and faded pictures
whitebalance X Y  a spot that should be grey or white  or  whitebalance auto; temperature N (above 0 warmer, or 5200K), tint N (above 0 magenta)
vibrance, saturation, and one colour alone: orange light 15, blue saturation -20, green hue 10 (red orange yellow green aqua blue purple magenta)
grayscale [red 20 blue -40]  black and white, with colours made lighter or darker
match FILE [STRENGTH]  takes over the look of another photo
recolor #RRGGBB  gives something another colour and keeps its light and folds, inside on AREA:

Only a part
on AREA: change, change   for example on background: exposure -0.4, saturation -15   or   on oval 40% 20% 20% 30%: shadows 25
AREA: subject, background, sky, faces, box X Y W H, oval X Y W H, top N, bottom N, left N, right N (fades out over N % of the picture), light, dark, not AREA, AREA in X Y W H

Cutting out and putting together
cutout  frees the subject, hair included; cutout X Y WIDTH HEIGHT only what is in the box, cutout X Y the thing at that spot, cutout 2 the second one found. Save as .png
background COLOR | FILE | blur N  behind the subject (cuts it out first when needed); blur grows with the distance from where it stands
onto FILE X Y HEIGHT  puts the subject into another photo: X Y where its feet stand, HEIGHT how tall it is there, in percent. Light and colour are matched
frame WIDTH HEIGHT [FILL]  places the cut-out centred on a new canvas, filling FILL percent (85)
shadow standing|lying [STRENGTH], shadow own (right after cutout: keeps the photo's own shadow), shadow thrown ANGLE LENGTH [STRENGTH] (0 falls to the right, 90 towards you, 180 left, 270 away)

Taking out and repairing
remove X Y WIDTH HEIGHT  a box round the thing and its shadow: finds the thing in it and fills in what was behind
remove all X Y WIDTH HEIGHT  everything in the box (a date stamp, writing), remove line X1 Y1 X2 Y2 WIDTH (a cable, a scratch)
clean [N]  dust and scratches, denoise [N] (45), sharpen [N] (40), blur N

Paper and screenshots
scan [color|gray|bw]
box X Y W H [COLOR] [N] (settles evenly round what it finds there; N puts the step's number on its corner), arrow X1 Y1 X2 Y2 [COLOR] (tip last), number X Y N [COLOR] (one without a box), note X Y TEXT, highlight X Y W H (lies on the lines of writing there), spotlight X Y W H, zoom X Y W H TOX TOY [TIMES] (an enlarged view beside it), stage [PIXELS] [COLOR] (margin, round corners and shadow round a screenshot)
hide X Y W H (every line of writing there gets its own bar, so one box may cover a whole block), hide private (e-mail addresses, phone and account numbers), hide emails, hide phones, hide numbers, hide faces, hide text Anna Virtanen, Kotikatu 3

Writing and shapes
text X Y SIZE COLOR [bold] [center|right] [font ""NAME""] TEXT, line X1 Y1 X2 Y2 COLOR WIDTH, rect X Y W H COLOR [fill], paste FILE X Y [OPACITY], opacity N, transparent COLOR [TOLERANCE]
Words that belong to a design (a thumbnail, a post, a cover) are set better by the design tool: kind sheet with this picture.";

        public static bool Known(ToolContext ctx) { return DesignGuide.Said(ctx, Title + "\n"); }

        public static string For(ToolContext ctx)
        {
            string none = PictureModels.Ready ? "" : "\n\nThere is no make_picture here: it needs an OpenRouter key in Settings > Models. If a new picture would really help, say that to the user.";
            return Known(ctx) ? "You have the guide for pictures above. Look at this one, decide what it is about and what disturbs, then edit it." : Title + "\n\n" + Craft + "\n\n" + Changes + "\n\nThen look at what comes back: the whole picture, the closer views, the measured values. Put right what shows and save again under the same name. The original stays as it is, unless the user wants it replaced." + none;
        }

        public const string Who = "You are the picture editor who decides whether an edited photograph goes out. You go by what can be seen in the pictures. Your own taste doesn't count.";

        public const string Ask = "The first picture is the original, the second the edited one" + ", and if there are more, they show parts of the edited one closer. It is one step or one piece of the work: whatever else the user asked for (words on it, an icon, another size) comes later or is made separately, so say nothing about that. Did the edit do what was asked, and can one see that it was edited? At most three points, the worst first, each with the place, what is wrong and the smallest change that puts it right. What counts, in this order:\n" +
            "1. What was asked for isn't done, or something people care about was lost, changed or cut off.\n" +
            "2. The edit shows: smeared or repeated patterns where something was taken out, a rest of it or of its shadow, frayed or hard edges, a light or dark rim, something that floats, light from two sides, plastic skin, colours that nobody has seen in nature, halos, blotches.\n" +
            "3. It is still tilted, too dark, too flat, off in colour, or something at the edge pulls the eye away.\n" +
            "Not your job: another style, another crop for its own sake, more effects. A place where something was taken out can't become exactly what was really there; it only has to look right at the size it will be seen. If it is good, answer only: Good as it is.";

        public const string Last = "\nThis is the improved version. Name only what somebody who doesn't know the original would notice at first sight. If there is nothing like that, answer only: Good as it is.";
    }
}
