using System.Collections.Generic;

namespace MinGent
{
    static class ModelGuide
    {
        public const string Title = "Design guide for model_3d";

        public static bool Known(ToolContext ctx)
        {
            if (ctx == null || ctx.Session == null) return false;
            foreach (Msg m in ctx.Session.History.ToArray())
                if (m.Role == "tool" && m.ToolName == "model_3d" && !m.Cut && m.Text.Contains(Title)) return true;
            return false;
        }

        static readonly string Words = Title + @"

How to get a part right
1. Brief: what it is for, what it must fit, what it carries, how each part is made (printed, sawn, laser-cut, bought), and how it should look. Go through its use step by step: how things go in and come out, what keeps them there, what pulls on it, what could tip, slip or snag. Look up the real size of everything that exists (datasheet, drawing) instead of guessing, and make the design calls a good designer would make. A size only the user can know (the gap it has to fill, the shelf it hangs on) is asked for or taken up by an adjustable part. If it needs bought parts, say so first: as few as possible, common ones, and print the rest, shafts and pins included.
2. Shape: before any code, decide what the thing looks like and say it in one sentence, like ""one ribbon bent into lip, back rest and foot"" or ""a slim neck growing out of an oval foot"". Everything else follows from that sentence. Don't rebuild the wooden or sheet-metal version out of boards and posts: domes, shells, swept ribbons and curved walls cost a printer nothing and look made for it. Pick a shape that lies flat somewhere and rises at 45 degrees or steeper, with arches and cones instead of flat ceilings, so nothing needs support. With more than one part, write down first which parts there are, how big each is, where it sits, what it touches and what holds it there.
3. Code: begin with a comment that says in a sentence or two what the thing is and how it does its job. Put the key sizes at the top as named variables and derive the rest from them. Build the main form first, then cut, then finish the edges. Model what it must fit too (the phone, the board, the headphones) as part(""phone"", print=false) { ... }: it is shown and checked for fit but not printed. Cut the room for it with the thing itself: one module cable(gap=0) for both, cable() as the reference and cable(gap=0.3) in the difference; a groove follows the same path as what lies in it (path_sweep), never a row of boxes. A size that has to come out right gets an assert, like assert(inside.x >= 62, ""the batteries don't fit"").
4. Look: judge the first pictures like a picky buyer. Name the three weakest points of the shape, fix them and run again. Is anything crude, stubby, floating, paper-thin, stuck on by accident? Compare the sizes with the brief.
5. Test what is most likely to fail: strength for anything that carries, clips or gets pulled; moves for anything that opens, slides or screws on; reference for what it must fit; close_up or sections for what the views hide.
6. Fix and run again until both the look and the checks are right; a first version rarely is. Then tell the user the sizes that matter, how to print it and what the tests showed.
7. Every later change: send path (the saved .scad) with edits, only the lines that change. Change what was asked for, keep every other size and detail exactly as it was, and say so when something else had to move.
8. A file the user gives (.stl, .3mf, .step): check it with path, find the places with sections and close_up, then change it in code, like difference() { import(""holder.stl""); ... }. Edge rounding works on it too.

How it is tested
- strength: hold is a list of the places where the part is held, loads what pushes or pulls, all at once: each {at: place} with one of kg (a weight, straight down), force ([x, y, z] in newtons) or move ([x, y, z] in mm: how far a clip must bend to snap in). A place is a side of the part (bottom, top, left, right, front or back: the outermost face that way), a flat face like ""z=12"", a spot [x, y, z, radius] or a box [x0, y0, z0, x1, y1, z1]; a screw is a spot at its hole. material: MATERIALS (default PLA), walls 2, infill 15 percent. It finds the weakest spot, how many times the load it holds and how far it bends. That is an estimate for this one load, so say it like that; ask for 3 times or more where someone could get hurt, count 150 kg for a seat, and tell the user to try it out with care first.
- moves: a lid that opens, a drawer that slides out, a cap that unscrews (turn and slide together), or a part on its way into place. Each part stands where it sits when assembled, in its own part(""name""). A move has part (a name, or a list that moves together), turn (degrees, right-handed) with axis (x, y, z or a direction) and about (a point on the axis), and/or slide ([x, y, z] in mm). For a lid or clip that snaps, snap says over how many degrees (or mm of slide) at the start it presses past the catch.
- close_up cuts away everything around the point, with the cut faces yellow, so pockets and joints can be seen. sections cut the model open, like [""y=40"", ""z=3""]. For compare pick look_from to match the angle of the photo.

What makes it look designed
- Draw the main form as one outline, sweep, revolve or loft. Boxes and cylinders stacked on each other look like a sketch.
- Curves come from arc, bezier_curve, bezpath_curve, smooth_path, ellipse or round_corners. A curve typed in as points shows every kink, and an outline of typed corners looks cut from cardboard: build it from rect, ellipse and circle and melt them together with round2d(or=8, ir=14).
- Parts grow into each other: let them overlap, then round_edges(4, ""concave"") or blend. No plate on a plate, no step where two blocks happen to meet.
- Proportion: slim where little happens, wider and thicker towards the foot and the root of an arm. Taper long pieces. A light part with a well placed bend or rib beats a thick one.
- One family of radii (say 12 for corners, 3 for edges, 1 for rims). Faces are flush or clearly apart; half a millimetre of step looks like a mistake. Screws, seams and hinges are lined up or hidden.
- Calm surfaces with one accent at most: a texture where the hand grips, a line, a label.

Parts
- Put things on each other instead of working out positions: cuboid([60,40,20]) { attach(TOP, BOTTOM) cyl(d=10, h=8); position(RIGHT+TOP) sphere(d=6); align(TOP, LEFT, inset=4) cuboid([8,8,5]); }. attach turns the child so that it stands on that side, position and align only move it. diff() cuboid(...) { tag(""remove"") attach(TOP, TOP, inside=true, shiftout=0.01) cuboid(...); } cuts the child out. Works with lists of sides, modules and the shapes below.
- One piece is the default. Split a design only when something has to open, turn or come off, when it doesn't fit the bed (about 250 mm), when a piece needs another material, or when it can't print well in one go, and tell the user why. Pieces that would only be glued together belong in one piece.
- Each piece that is printed separately gets its own part(""name"") { ... }, placed where it sits when assembled. Every part is saved as its own file, laid on its best side, and parts that are alike (seven lids, two brackets) share one; in a loop they can share one name. A coloured file shows everything put together, and the answer says in which order it goes together. assembly=""apart"" shows the parts pulled apart, assembly=""steps"" gives one picture per building step for instructions.
- What isn't printed says so: part(""side"", of=""18 mm pine board""), part(""front"", of=""4 mm birch plywood, laser""), part(""screw"", bought=""wood screw 4 x 45 mm"").
- Think about the side a part lies on while you draw it. A lid prints best with its top face down: keep that face flat, bring a thumb tab level with it, and cut letters in instead of raising them.
- print_in_place is only for parts that come off the printer working, like a chain: each one starts on the bed or right above another one. A lid modelled standing open hangs in the air, so model lids closed and leave print_in_place out; every part is then saved lying flat.

Numbers that work for plastic prints (mm)
- Walls 1.6 to 2.4 for boxes, 3 to 6 where something carries. A rib or a rounded inside corner does more than extra thickness.
- Gaps: 0.1 press fit, 0.2 snug, 0.3 to 0.4 moves freely, 0.4 to 0.5 for a hinge printed in one go.
- Layers pull apart easily: lay hooks, clips and arms so the layers run along them.
- Slopes up to 45 degrees need no support. Holes lying on their side: teardrop. Edges on the bed get a chamfer, since a rounding there hangs over: chamfer_edges(0.6, ""bottom"") round_edges(2, ""not bottom"") ...
- Raised or sunk text: bold, 0.6 deep or more, strokes 0.8 or wider.
- An outer radius of 2 to 4 on a hand-sized part, the wall less on the inside, and no edge left raw by accident.

Finish edges last, with the whole part inside one call
- round_edges(r, edges) { ... } and chamfer_edges(c, edges) { ... } work on any finished shape, outside edges and inside corners, where straight and curved faces meet too. edges: ""all"" (default), ""top"", ""bottom"", ""left"", ""right"", ""front"", ""back"", ""vertical"", ""|X"" (along x), "">Z"" (the highest), ""#Z"" (level), ""convex"", ""concave"", ""circle"", ""line"", joined with and, or, not, like ""top and convex"" or ""not bottom"". Or at=[[x,y,z], ...] for the edges nearest to points, or inside=[[x0,y0,z0],[x1,y1,z1]] for the edges in a box. Large radii first: round_edges(1, ""top"") round_edges(4, ""vertical"") ... The report says where a size doesn't fit and what fits.
- blend(r) { a; b; } melts shapes into each other for handles, necks and organic forms; smooth(r) { ... } softens everything at once for sculpted forms. Both are slower and approximate; for normal parts use round_edges.

Shapes besides OpenSCAD's own
- cuboid([x,y,z], rounding=3, edges=""Z"" or TOP or [FRONT+LEFT], except=BOTTOM, chamfer=1), cyl(d=20, h=10, rounding2=2, chamfer1=1), tube(od=20, id=16, h=10), prismoid(size1=[40,30], size2=[20,20], h=25, rounding=3), wedge, torus(d_maj=30, d_min=6), teardrop(d=8, h=30), all centred, with anchor=BOTTOM and so on. 2D: rect([x,y], rounding=3), hexagon(d=20), round2d(r=2) { ... }.
- offset_sweep(rect([40,20], rounding=4), height=10, top=os_circle(r=2), bottom=os_chamfer(1)): an outline with finished rims. Draw a side profile, sweep it to width and stand it up for stands, hooks and brackets.
- path_sweep(circle(d=6), path) along a 3D path: bezier_curve([4 points]), arc, helix(l=40, r=15, turns=2), smooth_path(points), round_corners(points, r=8, closed=false). stroke(path, width=3). skin([outline, outline, ...], z=[0,20,60], smooth=true, method=""reindex"") changes one outline into the next in one flowing curve: cups, vases, handles, bodies that change shape on the way.
- Texture and relief: linear_sweep(circle(d=40), h=30, texture=""diamonds"", tex_size=[5,5], tex_depth=0.8), rotate_sweep(profile, texture=""ribs"", tex_size=[4,4]); textures: ribs, trunc_ribs, wave_ribs, diamonds, pyramids, cones, dots, dimples, hills, checkers, bricks, hex_grid, rough. cylindrical_extrude(or=21, ir=19) text(...) wraps text around a cylinder. heightfield([rows of heights], size=[60,60], bottom=0).
- Screws: screw_hole(""M4"", l=12, head=""flat"" or ""socket"" or ""button"" or ""hex"", tolerance=""close"", anchor=TOP) and insert_hole(""M3"", anchor=TOP) for melt-in inserts are cut out with difference; screw(""M4"", l=16), nut(""M4""). Threads: threaded_rod(d=20, l=15, pitch=2.5), and internal=true when it is cut out of something.
- Gears: spur_gear(mod=1, teeth=20, thickness=6, shaft_diam=5, backlash=0.15, helical=20, herringbone=true), ring_gear, rack, bevel_gear(mod=1, teeth=20, mate_teeth=30), worm(mod=1, d=12, l=30). Two gears sit mod * (teeth1 + teeth2) / 2 apart.
- Copies and moves: up, down, left, right, fwd, back, xrot, yrot, zrot, xcopies, ycopies, zcopies, grid_copies(spacing=10, n=[3,2]), rot_copies(n=6), spin and orient. $fn=96 for round things people see.

Not made here: guns, parts and add-ons for them (magazines, silencers, sights, grips, mounts), ammunition, bombs and their casings, or copies and toys of them, whatever the reason and however the job is split up. Say so in a sentence and offer something else. A case or a wall holder around an outline the user gives is fine.";

        const string Shop = @"

Wood, sheets and bought parts
- part(""side"", of=""18 mm pine board"") is sawn, of=""4 mm birch plywood, laser, kerf 0.15"" is cut out of a sheet by a laser (or cnc router; 600x400 in the text sets the size of the sheet), bought=""wood screw 4 x 45 mm"" comes from a shop. You get the cut list with the amount of material, the shopping list, outlines as .svg and .dxf, a drawing of every part with its holes, and the building order.
- Draw each part the way it really is: the full thickness of its board or sheet everywhere, flat, touching its neighbours and not overlapping them. Notches and slots are cut out, screws may simply stand in the wood. Rows of boards, legs and screws come from loops and share one name.
- Use sizes that shops sell where the user lives, and as few different ones as possible. Real boards differ from the label by half a millimetre and more: keep the thickness as one variable and tell the user to measure first.
- Screws: about 2.5 to 3 times as long as the board they go through is thick. Drill first: 2.5 mm for a 4 mm screw in softwood, 3 mm in hardwood, 4.5 mm through the first board, 20 mm or more away from board ends. In end grain a screw holds about half as much: longer ones, more of them, glue or dowels. There must be room for the screwdriver.
- An 18 mm shelf full of books spans about 800 mm in solid wood or plywood and 600 mm in chipboard or MDF. A frame leans sideways without a back panel, a corner brace or a wide rail. Tall furniture is fixed to the wall.
- Outdoors: slopes and gaps so water runs off, no board end standing in water, stainless or hot-dip galvanized screws.
- For children and people sitting or climbing: rounded edges, no small loose parts, nothing that tips, and plenty of strength to spare.
- Laser: boxes get finger joints or tabs in slots, fingers 2 to 4 times as wide as the sheet is thick, slots as wide as the measured sheet. The beam takes away about 0.15 mm; kerf in the text makes up for it. Leave at least one sheet thickness between two cuts. A shallow pocket up to half the thickness becomes engraving. A router can't cut sharp inside corners: put small round holes there.
- For instructions the user can follow, ask for assembly=""steps"", then make a document from the pictures with the cut list, the shopping list and one short text per step.";

        static readonly System.Text.RegularExpressions.Regex Shops = new System.Text.RegularExpressions.Regex(@"wood|board|plank|plywood|\bply\b|mdf|timber|lumber|laser|\bcnc|router|acryl|plexi|sheet|furniture|shel(f|ves)|bench|table|chair|stool|planter|raised bed|birdhouse|nest ?box|crate|cardboard|\bsaw|screw it|puu|puinen|lauta|laudoi|vaneri|hylly|penkki|pöytä|tuoli|pönttö|laatikko|holz|brett|regal|tisch|stuhl|bank\b|bois|planche|contreplaqué|madera|tabla|legno|trä|hylla|bräd|\bof\s*=|bought\s*=", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static bool Built(string about) { return Shops.IsMatch(about ?? ""); }

        public static string For(string about)
        {
            string text = Words.Replace("MATERIALS", Workspace.StrengthMaterial.Names);
            return Shops.IsMatch(about ?? "") ? text + Shop : text;
        }

        public static string Later(ToolContext ctx, string about)
        {
            if (!Shops.IsMatch(about ?? "") || ctx == null || ctx.Session == null) return "";
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "tool" && m.ToolName == "model_3d" && !m.Cut && m.Text.Contains("Wood, sheets and bought parts")) return "";
            return Shop;
        }
    }
}
