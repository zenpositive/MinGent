using System;
using System.Collections.Generic;
using System.Text;

namespace MinGent
{
    static class ModelExamples
    {
        sealed class Example
        {
            public readonly string Name, Code;
            public readonly string[] Words;
            public Example(string name, string words, string code) { Name = name; Words = words.Split(' '); Code = code; }
        }

        static bool Is(string token, string word) { return token.StartsWith(word, StringComparison.Ordinal) && token.Length <= word.Length + 2; }

        static int Score(Example e, List<string> tokens)
        {
            int score = 0;
            foreach (string n in e.Name.Split(' ')) if (tokens.Exists(delegate(string t) { return Is(t, n); })) score += 3;
            foreach (string w in e.Words) if (tokens.Exists(delegate(string t) { return Is(t, w); })) score++;
            return score;
        }

        public static string Near(string about, Predicate<string> seen)
        {
            List<string> tokens = new List<string>();
            StringBuilder one = new StringBuilder();
            foreach (char c in (about ?? "").ToLowerInvariant() + " ")
            {
                if (char.IsLetter(c)) { one.Append(c); continue; }
                if (one.Length > 0) tokens.Add(one.ToString());
                one.Length = 0;
            }
            List<KeyValuePair<int, Example>> found = new List<KeyValuePair<int, Example>>();
            foreach (Example e in All)
            {
                int score = Score(e, tokens);
                if (score > 0) found.Add(new KeyValuePair<int, Example>(score, e));
            }
            found.Sort(delegate(KeyValuePair<int, Example> a, KeyValuePair<int, Example> b) { return b.Key.CompareTo(a.Key); });
            StringBuilder sb = new StringBuilder();
            int most = 0, given = 0;
            foreach (KeyValuePair<int, Example> f in found)
            {
                if (given == 2 || f.Key * 2 < most || (given == 1 && f.Key < 2)) break;
                most = Math.Max(most, f.Key);
                given++;
                string code = f.Value.Code.Trim();
                if (seen != null && seen(code.Substring(0, code.IndexOf('\n')))) continue;
                sb.Append("\n\nExample \"").Append(f.Value.Name).Append("\":\n").Append(code);
            }
            if (sb.Length > 0) sb.Insert(0, "\n\nWorked examples near this job. Take over how they are built: the main form from one outline, sweep or revolve, parts that grow into each other, sizes derived from what has to fit, finished edges. The look and the sizes are yours to design for this job.");
            sb.Append("\n\n").Append(sb.Length > 0 ? "More examples" : "Worked examples").Append(" by name, with brief \"example: jar\": ");
            for (int i = 0; i < All.Length; i++) sb.Append(i > 0 ? ", " : "").Append(All[i].Name);
            return sb.Append('.').ToString();
        }

        static readonly Example[] All =
        {
            new Example("stand", "headphone headset stand holder lamp trophy microphone monitor column neck tall display pedestal", @"// Headphone stand: a stem rises from the back of the foot, leans in over its middle and opens like a goblet into the headband rest
height = 250;  foot = [124, 164, 12];  rest = [92, 46];
$fn = 96;

module foot() offset_sweep(ellipse(d=[foot.x, foot.y]), height=foot.z, top=os_circle(r=6), bottom=os_chamfer(1));
module stem() skin([                                  // widens by less than 45 degrees, so nothing needs support
    move([0, 50], rect([48, 20], rounding=8)),
    move([0, 44], rect([38, 16], rounding=7)),
    move([0, 26], rect([34, 16], rounding=7)),
    move([0, 8], rect([46, 24], rounding=9)),
    move([0, 0], rect([rest.x-6, rest.y-4], rounding=13)),
    move([0, 0], rect(rest, rounding=14))],
  z=[foot.z-4, 80, 150, 195, height-20, height], slices=20, smooth=true);
round_edges(9, ""concave"") union() {
  foot();
  round_edges(3, ""top"") intersection() {              // the top follows the headband
    stem();
    hull() { translate([0, 0, height-80]) xrot(90) cyl(r=80, h=200);  cuboid([160, 200, 1], anchor=BOTTOM); }
  }
}
"),
            new Example("phone", "tablet laptop book ebook reader kindle ipad easel stand rest dock", @"// Phone stand: a single ribbon forms lip, back rest, rear leg and foot. Prints lying on its side, so the layers run along the bends
width = 76;  thick = 5;  lean = 68;  shelf = 15;  back = 98;
$fn = 64;
u = [cos(lean), sin(lean)];  v = [sin(lean), -cos(lean)];
heel = [27, 13];  lip = heel - v*shelf;  top = heel + u*back;
line = round_corners([lip + u*13, lip, heel, top, [100, thick/2], [6, thick/2]], r=[4, 5, 10, 10], closed=false);

difference() {
  chamfer_edges(0.6, ""bottom"") round_edges(1.2, ""not bottom"") linear_extrude(width) stroke(line, width=thick);
  translate(concat((lip + heel)/2, [width/2])) zrot(lean - 90) cuboid([9, 16, 14]);        // the plug comes up through the shelf
}
"),
            new Example("hook", "hang hanger coat towel bag key wall ribbon door", @"// Coat hook: one ribbon runs down the wall and curls forward into the hook. Prints lying on its side
wide = 24;  thick = 6;  tall = 95;  reach = 42;
$fn = 64;
line = bezpath_curve([[0,tall], [0,60], [0,40], [0,24], [0,-6], [reach,-10], [reach,22]], splinesteps=48);

difference() {
  chamfer_edges(0.8, ""bottom"") round_edges(2, ""not bottom"") linear_extrude(wide) stroke(line, width=thick);
  for (y = [tall-10, tall-42]) translate([thick/2, y, wide/2]) yrot(90) screw_hole(""M4"", l=thick+1, head=""flat"", anchor=TOP);
}
"),
            new Example("bracket", "shelf mount support angle brace gusset arm wall load carry corner strut", @"// Shelf bracket: two plates joined by a web with a curved inside, so the force flows round the corner
arm = 120;  leg = 90;  wide = 32;  plate = 5;  web = 6;
$fn = 96;

module side() difference() {               // seen from the side: L with a curved web
  square([arm, leg]);
  translate([arm, leg]) scale([(arm-plate-8)/(leg-plate-8), 1]) circle(leg-plate-8);
}
chamfer_edges(0.6, ""bottom"") round_edges(1.5, ""not bottom"") difference() {
  union() {
    cube([arm, wide, plate]);
    cube([plate, wide, leg]);
    translate([0, (wide+web)/2, 0]) xrot(90) linear_extrude(web) side();
  }
  for (x = [arm-14, 48], y = [7.5, wide-7.5]) translate([x, y, plate]) screw_hole(""M4"", l=plate+1, anchor=TOP);
  for (z = [leg-12, 38], y = [7.5, wide-7.5]) translate([plate, y, z]) yrot(90) screw_hole(""M4"", l=plate+1, anchor=TOP);
}
"),
            new Example("hinged box", "hinge lid latch snap click case clamshell opens open close card kit", @"// Box with a hinged lid. A length of 1.75 mm filament is the hinge pin; a hidden ridge clicks the lid shut
inside = [84, 54, 30];  wall = 2.2;  lid_h = 12;  corner = 8;
gap = 0.25;  pin = 2.1;  barrel = 7;  knuckle = 11;
$fn = 64;
out = [inside.x + 2*wall, inside.y + 2*wall];  base_h = inside.z + 2*wall - lid_h;
hinge = [0, out.y/2 + barrel/2 + 0.3, base_h];

module shell(h) difference() {
  offset_sweep(rect(out, rounding=corner), height=h, bottom=os_circle(r=3));
  up(wall) offset_sweep(rect([inside.x, inside.y], rounding=corner-wall), height=h, bottom=os_circle(r=2));
}
module rim() difference() {                       // stands up into the lid and lines it up
  union() {
    up(base_h-5) linear_extrude(5) rect([inside.x+0.1, inside.y+0.1], rounding=corner-wall);
    up(base_h-1) linear_extrude(4.5) rect([inside.x-2*gap, inside.y-2*gap], rounding=corner-wall-gap);
  }
  up(base_h-5.01) prismoid(size1=[inside.x, inside.y], size2=[inside.x-3.3, inside.y-3.3], h=1.65, rounding=corner-wall-1);
  up(base_h-3.4) linear_extrude(10) rect([inside.x-3.3, inside.y-3.3], rounding=corner-wall-1.6);
}
module knuckles(first, side)                      // side: -1 for the base, 1 for the lid
  for (i = [first:2:4]) translate([(i-2)*knuckle, 0, 0]) hull() {
    translate(hinge) xcyl(d=barrel, l=knuckle-0.4);
    translate([0, out.y/2-0.5, base_h + side*7]) cuboid([knuckle-0.4, 1, 5]);
  }
module pin_hole() translate(hinge) xcyl(d=pin, l=100);
module click(d) for (x = [-22, 22]) translate([x, -inside.y/2+gap, base_h+1.8]) xcyl(d=d, l=14);

part(""base"") difference() {
  union() { shell(base_h); rim(); knuckles(0, -1); click(1.3); }
  pin_hole();
}
part(""lid"") difference() {
  union() { up(base_h+lid_h) zflip() shell(lid_h); knuckles(1, 1); }
  pin_hole();
  click(1.6);
  translate([0, -out.y/2-7, base_h]) scale([1.5, 1, 0.5]) sphere(d=17);   // finger scoop
}
"),
            new Example("box", "lid container case storage friction snug", @"// Round-cornered box with a lift-off lid. The lid sits flush and a rim lines it up
inside = [100, 64, 38];  wall = 2.4;  corner = 12;  lid_h = 10;  gap = 0.2;
$fn = 96;
out = [inside.x + 2*wall, inside.y + 2*wall];  base_h = inside.z + 2*wall - lid_h;

module shell(h) difference() {
  offset_sweep(rect(out, rounding=corner), height=h, bottom=os_circle(r=4));
  up(wall) offset_sweep(rect([inside.x, inside.y], rounding=corner-wall), height=h, bottom=os_circle(r=3));
}
part(""base"") difference() {
  shell(base_h);
  up(base_h-4) linear_extrude(5) rect([inside.x+wall, inside.y+wall], rounding=corner-wall/2);   // step for the lid's rim
}
part(""lid"") up(base_h+lid_h) zflip() {
  shell(lid_h);
  up(lid_h-1) linear_extrude(4.6) difference() {
    rect([inside.x+wall-2*gap, inside.y+wall-2*gap], rounding=corner-wall/2-gap);
    rect([inside.x, inside.y], rounding=corner-wall);
  }
}
"),
            new Example("enclosure", "electronics electronic board circuit raspberry pi arduino esp pcb case housing vent usb sensor port screw", @"// Case for a small circuit board: standoffs, a port, air slots and a screwed lid
board = [58, 32, 1.6];  hole = [51.5, 25.5];  above = 16;  below = 5;      // board, its screw holes, room over and under it
wall = 2.2;  gap = 1;  corner = 5;
$fn = 48;
inside = [board.x + 2*gap, board.y + 2*gap + 12];  h = wall + below + board.z + above;
out = [inside.x + 2*wall, inside.y + 2*wall];  post = [inside.x/2 - 3, inside.y/2 - 3];

part(""case"") difference() {
  union() {
    difference() {
      offset_sweep(rect(out, rounding=corner), height=h, bottom=os_chamfer(1));
      up(wall) linear_extrude(h) rect(inside, rounding=corner-wall);
    }
    for (x = [-1,1]*hole.x/2, y = [-1,1]*hole.y/2) translate([x, y, wall-0.01]) cyl(d=6, h=below, anchor=BOTTOM);     // board rests here
    up(wall-0.01) linear_extrude(h-wall) intersection() {                        // screw posts grown into the corners
      rect(out - [1,1], rounding=corner);
      for (x = [-1,1]*post.x, y = [-1,1]*post.y) translate([x, y]) hull() { circle(d=7); translate([sign(x), sign(y)]*4) circle(d=7); }
    }
  }
  for (x = [-1,1]*hole.x/2, y = [-1,1]*hole.y/2) translate([x, y, wall+below]) cylinder(d=2.1, h=9, center=true);   // M2.5 bites into the plastic
  for (x = [-1,1]*post.x, y = [-1,1]*post.y) translate([x, y, h]) insert_hole(""M3"", anchor=TOP);
  translate([out.x/2, 0, wall+below+board.z+1.7]) cuboid([10, 9.6, 3.8], rounding=1.6, edges=""X"");        // USB-C
  for (i = [-4:4]) translate([i*5.2, 0, wall+below+board.z+9]) cuboid([2, out.y+10, 9], rounding=0.99, edges=""Y"");
}
part(""lid"") up(h) difference() {
  union() {
    linear_extrude(1) rect(out, rounding=corner);
    up(0.99) offset_sweep(rect(out, rounding=corner), height=1.6, top=os_circle(r=1.2));
  }
  for (x = [-1,1]*post.x, y = [-1,1]*post.y) translate([x, y, 2.59]) screw_hole(""M3"", l=4, head=""flat"", anchor=TOP);
}
part(""board"", print=false) up(wall+below) linear_extrude(board.z) rect([board.x, board.y], rounding=2);
"),
            new Example("clip", "pipe rod tube cable snap spring broom hose clamp grip ring", @"// Snap clip for a rod or pipe: one curved ribbon that springs open, a foot melted onto it, one screw. Prints lying on its side
rod = 25;  wall = 3;  wide = 16;  opens = 0.82;      // the mouth is 82 % of the rod
$fn = 96;
r = rod/2 + 0.15;  mid = r + wall/2;  a = asin(opens*rod/2/r) + 7;
tip = mid*[sin(a), cos(a)] + [4.6, 4.2];             // lead-in: the ends turn outwards

difference() {
  chamfer_edges(0.5, ""bottom"") round_edges(0.8, ""not bottom"") linear_extrude(wide) round2d(ir=2.5) {
    stroke(concat([[-tip.x, tip.y]], arc(r=mid, angle=[90+a, 450-a]), [tip]), width=wall);
    translate([0, -r-wall-1]) rect([36, 5.5], rounding=2.5);
  }
  translate([0, 1-r, wide/2]) xrot(-90) screw_hole(""M4"", l=16, head=""flat"", counterbore=1.6, anchor=TOP);     // head sits below the rod
}
"),
            new Example("tray", "organizer organiser drawer insert compartment caddy desk sorter bin pocket", @"// Desk tray: soft outside, scooped pockets so small things slide out
size = [180, 84, 26];  wall = 2.4;  corner = 14;  scoop = 10;
$fn = 72;
cols = [52, 118];                                   // widths of the two columns
module pocket(x, y, w, d) translate([x, y, 3]) offset_sweep(rect([w, d], rounding=corner-wall), height=size.z, bottom=os_circle(r=scoop));

round_edges(1.1, ""top"") difference() {
  offset_sweep(rect([size.x, size.y], rounding=corner), height=size.z, bottom=os_circle(r=3));
  left = -size.x/2 + wall;  d = size.y - 2*wall;
  pocket(left + cols[0]/2, 0, cols[0], d);
  for (s = [-1, 1]) pocket(left + cols[0] + wall + cols[1]/2, s*(d+wall)/4, cols[1], (d-wall)/2);
}
"),
            new Example("dish", "soap drain drip sink spout spoon rest valet bowl plate saucer ashtray bath shower", @"// Soap dish: one soft outline runs out into a spout over the sink. The floor slopes to it, the ribs keep the soap level and dry
size = [124, 86, 19];  wall = 3;  corner = 28;  spout = [30, 30];  slope = 3.5;
$fn = 96;
module outline(grow=0, more=0) offset(r=grow) round2d(ir=22) {
  rect([size.x, size.y], rounding=corner);
  translate([0, -size.y/2 - spout.y/2 + 8 - more]) rect([spout.x, spout.y + 16 + 2*more], rounding=[0, 0, 9, 9]*(more > 0 ? 0 : 1));
}
module bowl() translate([0, -size.y/2 - spout.y, wall]) xrot(slope) translate([0, size.y/2 + spout.y, 0])
  round_edges(7, ""bottom"") linear_extrude(50) outline(-wall, 6);

chamfer_edges(0.8, ""bottom"") round_edges(1.4, ""not bottom and convex"") union() {
  difference() {
    linear_extrude(size.z) outline();
    bowl();
  }
  intersection() {                                                             // ribs: level on top, they end before the spout
    for (x = [-38:19:38]) hull() for (y = [-22, 28]) translate([x, y, 0]) cylinder(d=4, h=13);
    linear_extrude(size.z) outline(-wall-3);
  }
}
"),
            new Example("planter", "pot vase plant flower ribs saucer shade cup bowl lamp round", @"// Planter with fine ribs, a calm rim, drain holes and a saucer
top_d = 120;  height = 105;  wall = 3;
$fn = 120;
side = bezpath_curve([[40,0], [52,10], [58,45], [60,75], [61,90], [60,97], [60,height]], splinesteps=24);

part(""pot"") difference() {
  union() {
    rotate_sweep(side, texture=""wave_ribs"", tex_size=[7, 7], tex_depth=1.6, tex_taper=0.12);
    up(height-9) offset_sweep(circle(d=top_d+4), height=9, top=os_circle(r=2), bottom=os_circle(r=3));
  }
  up(4) rotate_sweep([[0,0], [33,0], for (p = side) if (p.y > 4) [p.x-wall, p.y-4], [top_d/2-wall, height+1], [0, height+1]]);
  for (a = [0:60:359]) rotate(a) translate([18, 0, -1]) cylinder(d=6, h=10);
}
part(""saucer"") down(9) difference() {
  offset_sweep(circle(d=112), height=14, top=os_circle(r=1.4), bottom=os_circle(r=4));
  up(3) offset_sweep(circle(d=104), height=20, bottom=os_circle(r=5));
}
"),
            new Example("knob", "dial shaft potentiometer button grip turn stove", @"// Control knob for a 6 mm D shaft: grip you can feel, pointer you can see
d = 34;  h = 17;  shaft = 6.15;  flat = 4.65;  deep = 12;
$fn = 128;

difference() {
  union() {
    linear_sweep(circle(d=d), h=h-4, texture=""trunc_ribs"", tex_size=[3.6, h-4], tex_depth=0.7);
    up(h-4.01) offset_sweep(circle(d=d-3), height=4, top=os_circle(r=2.4));
  }
  down(0.01) linear_extrude(deep) intersection() { circle(d=shaft); translate([-10, flat - shaft/2 - 20]) square(20); }     // D shape
  down(0.01) cylinder(d1=shaft+1.4, d2=shaft-0.1, h=0.8);                     // lead-in
  translate([0, d/2-6.5, h]) cuboid([2, 8, 1.6], rounding=0.99, edges=""Z"");   // pointer
}
"),
            new Example("jar", "screw lid thread threaded cap bottle container canister", @"// Jar with a screw lid: wide 3 mm thread that prints cleanly, ribbed grip
inner = 56;  height = 62;  wall = 2.4;  pitch = 3;  neck = 11;  gap = 0.3;
$fn = 128;
thread = inner + 2*wall + 2.2;                      // outside of the neck thread

part(""jar"") difference() {
  union() {
    offset_sweep(circle(d=thread+3), height=height-neck, bottom=os_circle(r=5), top=os_circle(r=1.5));
    up(height-neck-0.01) threaded_rod(d=thread, l=neck, pitch=pitch, anchor=BOTTOM);
  }
  up(wall) offset_sweep(circle(d=inner), height=height, bottom=os_circle(r=6));
}
part(""lid"") up(height-neck+0.4) zrot(0.4/pitch*360) difference() {     // turned, so its thread follows the one on the jar
  union() {
    linear_sweep(circle(d=thread+3+1.4), h=neck, texture=""trunc_ribs"", tex_size=[4, neck], tex_depth=0.8);
    up(neck-0.01) offset_sweep(circle(d=thread+3+1.4), height=wall+1, top=os_circle(r=2.4));
  }
  down(0.01) threaded_rod(d=thread+2*gap, l=neck+0.4, pitch=pitch, internal=true, anchor=BOTTOM);
}
"),
            new Example("adapter", "duct hose vacuum funnel transition reducer nozzle fan vent loft coupler pipe", @"// Duct adapter: blends a round hose end into a flat slot with an even wall
hose = 100;  slot = [180, 40];  wall = 2;  grip = 25;  length = 90;
$fn = 96;
module form(grow) {                                 // outside when grow = wall, inside when grow = 0
  round_out = circle(d=hose+2*grow);  flat_out = rect(slot + [2,2]*grow, rounding=12+grow);
  skin([round_out, round_out, flat_out, flat_out], z=[0, grip, grip+length, 2*grip+length], slices=[2, 28, 2], method=""reindex"");
}
difference() {
  union() {
    form(wall);
    offset_sweep(circle(d=hose+2*wall+3), height=4, top=os_chamfer(1.2), bottom=os_chamfer(0.6));    // stop ring for the hose clamp
  }
  down(0.01) scale([1, 1, 1.001]) form(0);
}
"),
            new Example("handle", "pull drawer door grip cabinet grab bar", @"// Drawer pull: one flat bow with wide roots, screwed from behind. Prints lying on its side, so the layers run along the bow and it needs no support
holes = 96;  lift = 34;  wide = 16;  bar = 9;
$fn = 72;
bow = round_corners([[-holes/2, -5], [-holes/2, lift - bar/2], [holes/2, lift - bar/2], [holes/2, -5]], r=24, closed=false);

difference() {
  chamfer_edges(1, ""bottom"") round_edges(2, ""not bottom"") linear_extrude(wide) intersection() {
    round2d(ir=12, or=2.4) union() {
      stroke(bow, width=bar);
      for (x = [-1, 1]*holes/2) translate([x, 0]) rect([28, 13]);
    }
    translate([0, lift/2]) rect([holes + 60, lift]);                                         // flat back against the drawer
  }
  for (x = [-1, 1]*holes/2) translate([x, -0.01, wide/2]) xrot(-90) cylinder(d=3.4, h=16);   // M4 bites into the plastic
}
"),
            new Example("sign", "nameplate label text letters plate plaque tag keychain logo name number house badge", @"// Name sign: raised letters on a soft plate, hangs on two screws
label = ""Workshop"";  size = [150, 44, 4];
$fn = 72;
difference() {
  union() {
    offset_sweep(rect([size.x, size.y], rounding=10), height=size.z, top=os_circle(r=1.2), bottom=os_chamfer(0.5));
    up(size.z-0.01) linear_extrude(1.6) text(label, size=20, font=""Segoe UI:style=Bold"", halign=""center"", valign=""center"");
    up(size.z-0.01) linear_extrude(0.8) difference() { rect([size.x-7, size.y-7], rounding=7); rect([size.x-9.4, size.y-9.4], rounding=6); }
  }
  for (x = [-1, 1]*(size.x/2-22)) translate([x, 6, -0.01]) {                    // keyholes in the back
    cylinder(d=8.4, h=2.6);
    hull() { cylinder(d=4.2, h=2.6); translate([0, 8, 0]) cylinder(d=4.2, h=2.6); }
    up(1.2) hull() { cylinder(d=8.4, h=1.41); translate([0, 8, 0]) cylinder(d=8.4, h=1.41); }
  }
}
"),
            new Example("holder", "remote pocket wall cradle dock pen toothbrush controller tool mount charger caddy", @"// Wall pocket for a remote control: the real thing is modelled first and the pocket follows it. The wall is the plane y = 0
thing = [46, 21, 158];  round = 8;  gap = 0.7;  wall = 2.4;  deep = 76;  back = 108;
$fn = 72;
out = [thing.x, thing.y] + [2,2]*(gap+wall);  mid = -out.y/2;
module thing(grow=0) translate([0, mid, wall+gap-grow]) cuboid(thing + [2,2,2]*grow, rounding=round+grow, edges=""Z"", anchor=BOTTOM);

part(""holder"") difference() {
  union() {
    translate([0, mid, 0]) offset_sweep(rect(out, rounding=[0, 0, round+3, round+3]), height=deep, bottom=os_chamfer(1), top=os_circle(r=1));
    up(3) cuboid([out.x, wall+gap, back-3], rounding=11, edges=[TOP+LEFT, TOP+RIGHT], anchor=BOTTOM+BACK);        // back plate, flat on the wall
  }
  thing(gap);
  hull() for (z = [deep-14, deep+20]) translate([0, -out.y, z]) ycyl(d=26 + (z > deep ? 12 : 0), l=20);    // thumb opening
  for (x = [-14, 14]) translate([x, -wall-gap, back-14]) xrot(90) screw_hole(""M4"", l=8, head=""flat"", anchor=TOP);
}
part(""remote"", print=false) thing();
"),
            new Example("figure", "chess piece bust figurine toy animal character sculpture statue organic creature ornament whale cat dog dinosaur fish bird", @"// Little whale: a few simple bodies, blend melts them into one skin. The flat belly prints without support
$fn = 96;
tail = bezier_curve([[-6,0,19], [-26,0,20], [-44,0,17], [-54,0,28], [-55,0,45]], splinesteps=24);
difference() {
  blend(6) {
    translate([6, 0, 19]) scale([1.32, 1, 0.93]) sphere(d=46);                                                       // body and head
    path_sweep(circle(d=34), tail, scale=[1, 0.8, 0.55, 0.36, 0.3], normal=[0,1,0]);                                 // thins towards the end
    for (s = [-1, 1]) translate([-55, s*10, 46]) rotate([s*-14, -8, s*30]) scale([0.62, 1.25, 0.36]) sphere(d=22);   // flukes
    for (s = [-1, 1]) translate([8, s*24, 9]) rotate([s*-24, 0, s*-34]) scale([1.3, 0.72, 0.36]) sphere(d=22);       // fins
  }
  translate([0, 0, -50]) cube(100, center=true);
  for (s = [-1, 1]) translate([26, s*15.4, 20]) sphere(d=4.6);                                                       // eyes
}
")
        };
    }
}
