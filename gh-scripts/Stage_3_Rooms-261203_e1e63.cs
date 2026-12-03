namespace ScriptParasite.Component261203_e1e63;

// =====================================================================
//  PALLADIAN GRAMMAR (Stiny & Mitchell, 1978) - STAGE 3: ROOM LAYOUT (rules 12-19)
//  Grasshopper C# Script component for Rhino 8.
//  Rhino 8 builds the RunScript signature from the component's parameters,
//  so before pasting this file into a new C# Script component, create these
//  parameters (right-click each one to set its type hint and item/list access):
//   Inputs : State (string, item), Choices (int, list), Random (bool, item), Seed (int, item)
//   Outputs: Grid, Rooms, Walls, Outer, Options, LabelPts, LabelTxt
//  Simplest: copy the ready-made component from the definition instead.
//  Units: 1 = one Vicentine foot; the standard wall is 2.
// =====================================================================
#region Usings
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
#endregion

public abstract class Script_Instance : GH_ScriptInstance
{
  /// <summary>
  /// STAGE 3 — ROOM LAYOUT (rules 12–19, fig. 7)
  /// Spaces of the wall pattern are concatenated, recursively, into
  /// rectangular, I-, T- or +-shaped rooms. At most one room is
  /// non-rectangular and it is bisected by the north–south axis.
  ///
  /// How to drive it:
  ///   The 'Options' output lists every rule application possible on the
  ///   current shape, numbered [0], [1], ... Add the number you want to the
  ///   'Choices' list; the next options then appear. Each entry of Choices
  ///   is one derivation step. Or set Random = true to derive automatically.
  ///
  /// Inputs
  ///   State     text state (the 'Grid' output of Stage 2)
  ///   Choices   List<int>  one option index per derivation step
  ///   Random    bool       derive randomly instead of using Choices
  ///   Seed      int        seed for Random
  /// Outputs
  ///   Grid      text state (for a Stage 4 component)
  ///   Rooms     room outlines (closed curves)
  ///   Walls     the wall pattern as a planar Brep – hatch this
  ///   Outer     outer face of the exterior wall
  ///   Options   the rule applications available now (index : rule : where)
  ///   LabelPts / LabelTxt   labels P and B (or C once the stage is finished)
  /// </summary>
  private void RunScript(
		string State,
		List<int> Choices,
		bool Random,
		int Seed,
		ref object Grid,
		ref object Rooms,
		ref object Walls,
		ref object Outer,
		ref object Options,
		ref object LabelPts,
		ref object LabelTxt)
  {
    string err;
    var st = PGState.Parse(State, out err);
    if (st == null) throw new Exception(err);
    if (st.Stage != 2 || st.Label != "B")
    {
      throw new Exception("Room-layout rules need the Stage 2 wall pattern with label B (got stage " + st.Stage + ", label " + st.Label + ").");
    }
    double tol = RhinoDoc.ActiveDoc != null ? RhinoDoc.ActiveDoc.ModelAbsoluteTolerance : 0.001;
    st.Stage = 3;

    if (Random)
    {
      var rnd = new System.Random(Seed);
      for (int step = 0; step < 200; step++)
      {
        var ms = PGRules.Matches(st);
        if (ms.Count == 0) break;
        // weights: merges 1.0, non-rectangular room 0.6; finishing (R19) grows likelier
        // each step so the result keeps a Palladian number of rooms
        int stp = step;
        var wts = ms.Select(m => m.Rule == 19 ? 0.1 + 0.3 * stp : (m.Rule >= 16 ? 0.6 : 1.0)).ToList();
        double t = rnd.NextDouble() * wts.Sum(); int pick = 0;
        for (; pick < wts.Count - 1; pick++) { t -= wts[pick]; if (t <= 0) break; }
        PGRules.Apply(st, ms[pick]);
      }
    }
    else if (Choices != null)
    {
      int step = 0;
      foreach (int ch in Choices)
      {
        var ms = PGRules.Matches(st);
        if (ms.Count == 0)
        {
          AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, string.Format("Stage 3 is finished (label C); choices after step {0} were ignored.", step));
          break;
        }
        if (ch < 0 || ch >= ms.Count)
        {
          AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, string.Format("Choice {0} at step {1} is out of range (0–{2}); derivation stopped there.", ch, step + 1, ms.Count - 1));
          break;
        }
        step++;
        PGRules.Apply(st, ms[ch]);
      }
    }

    var options = PGRules.Matches(st);
    var opt = new List<string>();
    for (int i = 0; i < options.Count; i++) opt.Add(string.Format("[{0}] {1}", i, options[i].Text));
    if (opt.Count == 0) opt.Add("Stage 3 complete (label C) — no further room-layout rules apply.");

    // ---- Geometry -----------------------------------------------------------
    var rooms = st.Spaces.Select(s => st.SpaceCurve(s, tol)).ToList();
    var outer = st.OuterRect();
    var boundary = new List<Curve> { outer.ToNurbsCurve() };
    boundary.AddRange(rooms);
    var walls = Brep.CreatePlanarBreps(boundary, tol);

    double off = 3 * st.Wall;
    double x0 = outer.Corner(0).X - off, x1 = outer.Corner(2).X + off;
    double y0 = outer.Corner(0).Y - off, y1 = outer.Corner(2).Y + off;
    var pts = new List<Point3d> {
      new Point3d(x0, y0, 0), new Point3d(x1, y0, 0), new Point3d(x1, y1, 0), new Point3d(x0, y1, 0),
      new Point3d(0, y0, 0), new Point3d(0, y1, 0) };
    var txt = new List<string> { "P", "P", "P", "P", st.Label, st.Label };

    Grid = st.Serialize();
    Rooms = rooms;
    Walls = walls;
    Outer = outer;
    Options = opt;
    LabelPts = pts;
    LabelTxt = txt;
  }

  // =====================================================================
  //  PALLADIAN-GRAMMAR STATE  (trimmed to what Stage 3 uses)
  //  The labelled shape is passed between components as plain text so
  //  that separate script components can exchange it without sharing
  //  compiled types.  Units: 1 = one Vicentine foot (wall = 2 feet).
  // =====================================================================
  public class PGSpace
  {
    // A space is one or more rectangular blocks of grid cells:
    // each part = {c0, c1, r0, r1}  (inclusive column / row indices).
    public List<int[]> Parts = new List<int[]>();
    public PGSpace() { }
    public PGSpace(int c0, int c1, int r0, int r1) { Parts.Add(new int[] { c0, c1, r0, r1 }); }
    public bool IsRect { get { return Parts.Count == 1; } }
    public int C0 { get { return Parts[0][0]; } }
    public int C1 { get { return Parts[0][1]; } }
    public int R0 { get { return Parts[0][2]; } }
    public int R1 { get { return Parts[0][3]; } }
    public string Shape
    {
      get
      {
        if (IsRect) return "rect";
        if (Parts.Count == 3 && Parts[0][1] - Parts[0][0] == Parts[2][1] - Parts[2][0] &&
            Parts[1][1] - Parts[1][0] < Parts[0][1] - Parts[0][0]) return "I";
        if (Parts.Count == 3) return "+";
        return "T";
      }
    }
    public string Serialize()
    {
      return string.Join("+", Parts.Select(p => string.Format("{0},{1},{2},{3}", p[0], p[1], p[2], p[3])));
    }
    public static PGSpace Parse(string s)
    {
      var sp = new PGSpace();
      foreach (var part in s.Split('+'))
      {
        var v = part.Split(',').Select(t => int.Parse(t.Trim())).ToArray();
        sp.Parts.Add(v);
      }
      return sp;
    }
  }

  public class PGState
  {
    public int Stage = 0;
    public string Label = "-";
    public double Wall = 2.0;
    public List<double> Cols = new List<double>();   // full list, west -> east (symmetric)
    public List<double> Rows = new List<double>();   // south -> north
    public List<PGSpace> Spaces = new List<PGSpace>();

    public int M { get { return (Cols.Count - 1) / 2; } }   // grid is (2m+1) x n

    static readonly System.Globalization.CultureInfo CI = System.Globalization.CultureInfo.InvariantCulture;

    // Column x-extents. The north-south axis (x = 0) bisects the central column.
    public List<Interval> ColX()
    {
      int m = M;
      var xs = new Interval[Cols.Count];
      xs[m] = new Interval(-Cols[m] / 2.0, Cols[m] / 2.0);
      for (int i = m + 1; i < Cols.Count; i++) { double a = xs[i - 1].Max + Wall; xs[i] = new Interval(a, a + Cols[i]); }
      for (int i = m - 1; i >= 0; i--) { double b = xs[i + 1].Min - Wall; xs[i] = new Interval(b - Cols[i], b); }
      return xs.ToList();
    }

    // Row y-extents. The origin (0,0) sits on the south edge of the central column.
    public List<Interval> RowY()
    {
      var ys = new List<Interval>();
      double y = 0;
      for (int j = 0; j < Rows.Count; j++) { ys.Add(new Interval(y, y + Rows[j])); y += Rows[j] + Wall; }
      return ys;
    }

    public Rectangle3d CellRect(int c0, int c1, int r0, int r1)
    {
      var xs = ColX(); var ys = RowY();
      return new Rectangle3d(Plane.WorldXY, new Interval(xs[c0].Min, xs[c1].Max), new Interval(ys[r0].Min, ys[r1].Max));
    }

    // Bounding rectangle of the grid (outer faces of the outermost cells)
    public Rectangle3d GridRect() { return CellRect(0, Cols.Count - 1, 0, Rows.Count - 1); }

    // Exterior wall outer face (rule 11): grid circumscribed at one wall thickness
    public Rectangle3d OuterRect()
    {
      var g = GridRect();
      return new Rectangle3d(Plane.WorldXY,
        new Interval(g.X.Min + g.Plane.OriginX - Wall, g.X.Max + g.Plane.OriginX + Wall),
        new Interval(g.Y.Min + g.Plane.OriginY - Wall, g.Y.Max + g.Plane.OriginY + Wall));
    }

    // Outline of a space. Rectangular spaces are a single rectangle spanning the
    // merged cells (the walls between them disappear). Non-rectangular spaces
    // (I, T, +) are the union of their parts plus the wall gaps that join them.
    public Curve SpaceCurve(PGSpace s, double tol)
    {
      if (s.IsRect) return CellRect(s.C0, s.C1, s.R0, s.R1).ToNurbsCurve();
      var xs = ColX(); var ys = RowY();
      var pieces = new List<Curve>();
      double eps = Math.Min(Wall * 0.25, 0.25);
      foreach (var p in s.Parts) pieces.Add(CellRect(p[0], p[1], p[2], p[3]).ToNurbsCurve());
      for (int i = 0; i < s.Parts.Count; i++)
        for (int j = 0; j < s.Parts.Count; j++)
        {
          var a = s.Parts[i]; var b = s.Parts[j];
          if (a[3] + 1 != b[2]) continue;                    // b directly north of a
          int c0 = Math.Max(a[0], b[0]), c1 = Math.Min(a[1], b[1]);
          if (c0 > c1) continue;
          var bridge = new Rectangle3d(Plane.WorldXY,
            new Interval(xs[c0].Min, xs[c1].Max),
            new Interval(ys[a[3]].Max - eps, ys[b[2]].Min + eps));
          pieces.Add(bridge.ToNurbsCurve());
        }
      var u = Curve.CreateBooleanUnion(pieces, tol);
      if (u != null && u.Length == 1)
      {
        var c = u[0];
        c.Simplify(CurveSimplifyOptions.All, tol, Rhino.RhinoMath.DefaultAngleTolerance);
        var pl = c.ToPolyline(0, 0, 0.01, 0, 0, tol, 0, 0, true);
        if (pl != null) { var poly = pl.ToPolyline(); poly.MergeColinearSegments(0.01, true); return poly.ToNurbsCurve(); }
        return c;
      }
      // fallback: return the first part if the union failed
      return pieces[0];
    }

    public string Serialize()
    {
      var sb = new StringBuilder();
      sb.AppendLine("PALLADIAN_GRAMMAR");
      sb.AppendLine("stage=" + Stage);
      sb.AppendLine("label=" + Label);
      sb.AppendLine("wall=" + Wall.ToString("R", CI));
      sb.AppendLine("cols=" + string.Join(";", Cols.Select(v => v.ToString("R", CI))));
      sb.AppendLine("rows=" + string.Join(";", Rows.Select(v => v.ToString("R", CI))));
      sb.AppendLine("spaces=" + string.Join("|", Spaces.Select(s => s.Serialize())));
      return sb.ToString();
    }

    public static PGState Parse(string text, out string error)
    {
      error = null;
      if (string.IsNullOrWhiteSpace(text) || !text.TrimStart().StartsWith("PALLADIAN_GRAMMAR"))
      { error = "Input is not a Palladian grammar state. Connect the 'Grid' output of the previous stage."; return null; }
      var st = new PGState();
      try
      {
        foreach (var raw in text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
          int k = raw.IndexOf('='); if (k < 0) continue;
          string key = raw.Substring(0, k).Trim(), val = raw.Substring(k + 1).Trim();
          switch (key)
          {
            case "stage": st.Stage = int.Parse(val); break;
            case "label": st.Label = val; break;
            case "wall": st.Wall = double.Parse(val, CI); break;
            case "cols": st.Cols = val.Split(';').Select(t => double.Parse(t, CI)).ToList(); break;
            case "rows": st.Rows = val.Split(';').Select(t => double.Parse(t, CI)).ToList(); break;
            case "spaces":
              st.Spaces = new List<PGSpace>();
              if (val.Length > 0) foreach (var s in val.Split('|')) st.Spaces.Add(PGSpace.Parse(s));
              break;
          }
        }
      }
      catch (Exception ex) { error = "Could not read grammar state: " + ex.Message; return null; }
      if (st.Cols.Count % 2 != 1 || st.Rows.Count < 1) { error = "Malformed grid in state."; return null; }
      return st;
    }
  }
  // ======================= end shared state =============================

  // =====================================================================
  //  STAGE 3 RULE ENGINE — rules 12–19 (fig. 7)
  //  Every rule preserves bilateral symmetry. Rules 12–15 merge rectangular
  //  spaces (label B kept); rules 16–18 make the single non-rectangular
  //  space (I, T, +), which must be bisected by the axis, and change B to C;
  //  rule 19 changes B to C without one. Once the label is C, Stage 3 ends.
  // =====================================================================
  public class PGMatch
  {
    public int Rule;
    public string Text;
    public List<PGSpace> Remove = new List<PGSpace>();
    public List<PGSpace> Add = new List<PGSpace>();
    public string NewLabel = "B";
  }

  public static class PGRules
  {
    static bool Same(PGSpace a, int c0, int c1, int r0, int r1)
    { return a.IsRect && a.C0 == c0 && a.C1 == c1 && a.R0 == r0 && a.R1 == r1; }

    static PGSpace Find(List<PGSpace> sp, int c0, int c1, int r0, int r1)
    { return sp.FirstOrDefault(s => Same(s, c0, c1, r0, r1)); }

    static PGSpace Mirror(PGState st, List<PGSpace> sp, PGSpace a)
    { int k = 2 * st.M; return Find(sp, k - a.C1, k - a.C0, a.R0, a.R1); }

    static bool OnAxis(PGState st, PGSpace a) { return a.IsRect && a.C0 + a.C1 == 2 * st.M; }   // bisected by the N–S axis
    static bool West(PGState st, PGSpace a) { return a.IsRect && a.C1 < st.M; }                 // wholly west of the axis

    static PGMatch Make(int rule, string text, string label, PGSpace[] rem, PGSpace[] add)
    {
      var m = new PGMatch { Rule = rule, Text = text, NewLabel = label };
      m.Remove.AddRange(rem); m.Add.AddRange(add); return m;
    }

    public static List<PGMatch> Matches(PGState st)
    {
      var res = new List<PGMatch>();
      if (st.Label != "B") return res;
      var sp = st.Spaces;
      var rects = sp.Where(s => s.IsRect).OrderBy(s => s.R0).ThenBy(s => s.C0).ToList();
      var axis = rects.Where(s => OnAxis(st, s)).ToList();
      var west = rects.Where(s => West(st, s)).ToList();

      // R12: west space | axis space | east mirror (same rows)  ->  one rectangle
      foreach (var mid in axis)
        foreach (var L in west)
        {
          if (L.C1 != mid.C0 - 1 || L.R0 != mid.R0 || L.R1 != mid.R1) continue;
          var R = Mirror(st, sp, L); if (R == null) continue;
          var n = new PGSpace(L.C0, R.C1, mid.R0, mid.R1);
          res.Add(Make(12, string.Format("R12  merge across the axis: cols {0}-{1}, rows {2}-{3}", n.C0, n.C1, n.R0, n.R1),
                       "B", new[] { L, mid, R }, new[] { n }));
        }

      // R13: two adjacent west spaces (and their east mirrors) -> two rectangles
      foreach (var a in west)
        foreach (var b in west)
        {
          if (b.C0 != a.C1 + 1 || a.R0 != b.R0 || a.R1 != b.R1) continue;
          var ma = Mirror(st, sp, a); var mb = Mirror(st, sp, b);
          if (ma == null || mb == null) continue;
          var n1 = new PGSpace(a.C0, b.C1, a.R0, a.R1);
          var k = 2 * st.M; var n2 = new PGSpace(k - b.C1, k - a.C0, a.R0, a.R1);
          res.Add(Make(13, string.Format("R13  merge east–west pair: cols {0}-{1}, rows {2}-{3} (+ mirror cols {4}-{5})",
                       n1.C0, n1.C1, n1.R0, n1.R1, n2.C0, n2.C1), "B", new[] { a, b, ma, mb }, new[] { n1, n2 }));
        }

      // R14: two stacked axis spaces with equal widths -> one rectangle
      foreach (var a in axis)
        foreach (var b in axis)
        {
          if (b.R0 != a.R1 + 1 || a.C0 != b.C0 || a.C1 != b.C1) continue;
          var n = new PGSpace(a.C0, a.C1, a.R0, b.R1);
          res.Add(Make(14, string.Format("R14  merge on the axis north–south: cols {0}-{1}, rows {2}-{3}", n.C0, n.C1, n.R0, n.R1),
                       "B", new[] { a, b }, new[] { n }));
        }

      // R15: two stacked west spaces (and their east mirrors) -> two rectangles
      foreach (var a in west)
        foreach (var b in west)
        {
          if (b.R0 != a.R1 + 1 || a.C0 != b.C0 || a.C1 != b.C1) continue;
          var ma = Mirror(st, sp, a); var mb = Mirror(st, sp, b);
          if (ma == null || mb == null) continue;
          var n1 = new PGSpace(a.C0, a.C1, a.R0, b.R1);
          var k = 2 * st.M; var n2 = new PGSpace(k - a.C1, k - a.C0, a.R0, b.R1);
          res.Add(Make(15, string.Format("R15  merge north–south pair: cols {0}-{1}, rows {2}-{3} (+ mirror cols {4}-{5})",
                       n1.C0, n1.C1, n1.R0, n1.R1, n2.C0, n2.C1), "B", new[] { a, b, ma, mb }, new[] { n1, n2 }));
        }

      // R16: wide / narrow / wide on the axis -> I-shaped space (B -> C)
      foreach (var mid in axis)
        foreach (var bot in axis)
        {
          if (bot.R1 + 1 != mid.R0) continue;
          var top = axis.FirstOrDefault(t => t.R0 == mid.R1 + 1 && t.C0 == bot.C0 && t.C1 == bot.C1);
          if (top == null || !(bot.C0 < mid.C0)) continue;
          var n = new PGSpace(); n.Parts.Add(bot.Parts[0]); n.Parts.Add(mid.Parts[0]); n.Parts.Add(top.Parts[0]);
          res.Add(Make(16, string.Format("R16  I-shaped room: rows {0}-{1} wide, rows {2}-{3} narrow, rows {4}-{5} wide",
                       bot.R0, bot.R1, mid.R0, mid.R1, top.R0, top.R1), "C", new[] { bot, mid, top }, new[] { n }));
        }

      // R17: wide over narrow on the axis -> T-shaped space (B -> C).
      // Also its reflection about an east–west line (inverted T), which keeps the axis.
      foreach (var a in axis)
        foreach (var b in axis)
        {
          if (b.R0 != a.R1 + 1) continue;              // b is north of a
          bool tee = a.C0 > b.C0;                      // wide north, narrow south (as drawn)
          bool inv = b.C0 > a.C0;                      // wide south, narrow north (reflected)
          if (!tee && !inv) continue;
          var n = new PGSpace(); n.Parts.Add(a.Parts[0]); n.Parts.Add(b.Parts[0]);
          res.Add(Make(17, string.Format("R17  T-shaped room{0}: rows {1}-{2} + rows {3}-{4}",
                       tee ? "" : " (inverted)", a.R0, a.R1, b.R0, b.R1), "C", new[] { a, b }, new[] { n }));
        }

      // R18: narrow / wide / narrow on the axis -> +-shaped space (B -> C)
      foreach (var mid in axis)
        foreach (var bot in axis)
        {
          if (bot.R1 + 1 != mid.R0) continue;
          var top = axis.FirstOrDefault(t => t.R0 == mid.R1 + 1 && t.C0 == bot.C0 && t.C1 == bot.C1);
          if (top == null || !(bot.C0 > mid.C0)) continue;
          var n = new PGSpace(); n.Parts.Add(bot.Parts[0]); n.Parts.Add(mid.Parts[0]); n.Parts.Add(top.Parts[0]);
          res.Add(Make(18, string.Format("R18  +-shaped room: rows {0}-{1} narrow, rows {2}-{3} wide, rows {4}-{5} narrow",
                       bot.R0, bot.R1, mid.R0, mid.R1, top.R0, top.R1), "C", new[] { bot, mid, top }, new[] { n }));
        }

      // R19: B -> C (finish the stage with rectangular rooms only)
      res.Add(Make(19, "R19  (s, {(0,0): B}) -> (s, {(0,0): C})  finish room layout", "C", new PGSpace[0], new PGSpace[0]));
      return res;
    }

    public static void Apply(PGState st, PGMatch m)
    {
      foreach (var r in m.Remove) st.Spaces.Remove(r);
      st.Spaces.AddRange(m.Add);
      st.Spaces = st.Spaces.OrderBy(s => s.Parts.Min(p => p[2])).ThenBy(s => s.Parts.Min(p => p[0])).ToList();
      st.Label = m.NewLabel;
    }
  }
  // ======================= end stage 3 rules ============================
}
