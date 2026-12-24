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

        public const string Text = Title + @"

How to get a part right
1. Brief: what it is for, what it must fit, what it carries, which side lies on the print bed, and how it should look. Go through its use step by step: how things go in and come out, what keeps them there, what pulls on it, what could tip, slip or snag. Look up the real size of everything that exists (datasheet, drawing) instead of guessing, and make the design calls a good designer would make. A size only the user can know (the gap it has to fill, the shelf it hangs on) is asked for or taken up by an adjustable part. If it needs bought parts, say so first: as few as possible, common ones, and print the rest, shafts and pins included.
2. Shape: before any code, decide what the thing looks like and say it in one sentence, like ""one ribbon bent into lip, back rest and foot"" or ""a slim neck growing out of an oval foot"". Everything else follows from that sentence. Don't rebuild the wooden or sheet-metal version out of boards and posts: domes, shells, swept ribbons and curved walls cost a printer nothing and look made for it. Pick a shape that lies flat somewhere and rises at 45 degrees or steeper, with arches and cones instead of flat ceilings, so nothing needs support.
3. Code: begin with a comment that says in a sentence or two what the thing is and how it does its job. Put the key sizes at the top as named variables and derive the rest from them. Build the main form first, then cut, then finish the edges. Model what it must fit too (the phone, the board, the headphones) as part(""phone"", print=false) { ... }: it is shown and checked for fit but not printed.
4. Look: judge the first pictures like a picky buyer. Name the three weakest points of the shape, fix them and run again. Is anything crude, stubby, floating, paper-thin, stuck on by accident? Compare the sizes with the brief.
5. Test what is most likely to fail: strength for anything that carries, clips or gets pulled; moves for anything that opens, slides or screws on; reference for what it must fit; close_up or sections for what the views hide.
6. Fix and run again until both the look and the checks are right; a first version rarely is. Then tell the user the sizes that matter, how to print it and what the tests showed.
7. Later changes start from the saved .scad: change what was asked for, keep every other size and detail exactly as it was, and say so when something else had to move. Never retype a part from memory.

What makes it look designed
- Draw the main form as one outline, sweep, revolve or loft. Boxes and cylinders stacked on each other look like a sketch.
- Curves come from arc, bezier_curve, bezpath_curve, smooth_path, ellipse or round_corners. A curve typed in as points shows every kink, and an outline of typed corners looks cut from cardboard: build it from rect, ellipse and circle and melt them together with round2d(or=8, ir=14).
- Parts grow into each other: let them overlap, then round_edges(4, ""concave"") or blend. No plate on a plate, no step where two blocks happen to meet.
- Proportion: slim where little happens, wider and thicker towards the foot and the root of an arm. Taper long pieces. A light part with a well placed bend or rib beats a thick one.
- One family of radii (say 12 for corners, 3 for edges, 1 for rims). Faces are flush or clearly apart; half a millimetre of step looks like a mistake. Screws, seams and hinges are lined up or hidden.
- Calm surfaces with one accent at most: a texture where the hand grips, a line, a label.

Parts
- One piece is the default. Split a design only when something has to open, turn or come off, when it doesn't fit the bed (about 250 mm), when a piece needs another material, or when it can't print well in one go, and tell the user why. Pieces that would only be glued together belong in one piece.
- Each piece that is printed separately gets its own part(""name"") { ... }, placed where it sits when assembled. Every part is saved as its own file, laid on its best side, and parts that are alike (seven lids, two brackets) share one. A coloured file shows everything put together.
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
- Copies and moves: up, down, left, right, fwd, back, xrot, yrot, zrot, xcopies, ycopies, zcopies, grid_copies(spacing=10, n=[3,2]), rot_copies(n=6), spin and orient. $fn=96 for round things people see.";
    }
}
