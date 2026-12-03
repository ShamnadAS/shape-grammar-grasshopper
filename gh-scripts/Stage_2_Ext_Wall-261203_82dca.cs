namespace ScriptParasite.Component261203_82dca;

// =====================================================================
//  PALLADIAN GRAMMAR (Stiny & Mitchell, 1978) - STAGE 2: EXTERIOR-WALL DEFINITION (rule 11)
//  Grasshopper C# Script component for Rhino 8.
//  Rhino 8 builds the RunScript signature from the component's parameters,
//  so before pasting this file into a new C# Script component, create these
//  parameters (right-click each one to set its type hint and item/list access):
//   Inputs : State (string, item)
//   Outputs: Grid, Outer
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
  /// STAGE 2 — EXTERIOR-WALL DEFINITION (rule 11, fig. 5)
  /// The grid is circumscribed by a rectangle one wall thickness outside it,
  /// forming the exterior wall. The wall pattern is that rectangle minus the
  /// grid spaces. Labels P (corners) and B (north/south) are introduced; B
  /// is the label that enables the room-layout rules of Stage 3.
  ///
  /// Inputs
  ///   State     text state (the 'Grid' output of Stage 1)
  /// Outputs
  ///   Grid      text state for Stage 3
  ///   Outer     outer face of the exterior wall
  /// </summary>
  private void RunScript(string State, ref object Grid, ref object Outer)
  {
    string err;
    var st = PGState.Parse(State, out err);
    if (st == null) throw new Exception(err);
    if (st.Stage != 1)
    {
      throw new Exception("Rule 11 applies to a completed Stage 1 grid (got stage " + st.Stage + ").");
    }

    // ---- Rule 11 --------------------------------------------------------------
    var outer = st.OuterRect();

    st.Stage = 2;
    st.Label = "B";
    st.Spaces = new List<PGSpace>();
    for (int r = 0; r < st.N; r++)
      for (int c = 0; c < st.Cols.Count; c++)
        st.Spaces.Add(new PGSpace(c, c, r, r));

    Grid = st.Serialize();
    Outer = outer;
  }

  // =====================================================================
  //  PALLADIAN-GRAMMAR STATE  (trimmed to what Stage 2 uses)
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
    public int N { get { return Rows.Count; } }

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
}
