namespace ScriptParasite.Component261203_e091f;

// =====================================================================
//  PALLADIAN GRAMMAR (Stiny & Mitchell, 1978) - STAGE 1: GRID DEFINITION (rules 1-10)
//  Grasshopper C# Script component for Rhino 8.
//  Rhino 8 builds the RunScript signature from the component's parameters,
//  so before pasting this file into a new C# Script component, create these
//  parameters (right-click each one to set its type hint and item/list access):
//   Inputs : CentreWidth (double, item), SideWidths (double, list), RowDepths (double, list),
//            Wall (double, item)
//   Outputs: Grid, Cells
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
  /// STAGE 1 — GRID DEFINITION (Stiny & Mitchell 1978, rules 1–10, fig. 3)
  /// Generates a bilaterally symmetric (2m+1) x n 'tartan' grid of rectangles,
  /// separated by one wall thickness, rooted at the origin with the
  /// north–south axis bisecting the central column.
  ///   R1      initial rectangle at the origin
  ///   R3, R5  add symmetric column pairs (R2 / R4 stop east–west growth)
  ///   R7      add a row on the axis; R8–R10 complete it across the columns
  ///   R6      stop north–south growth
  ///
  /// Inputs
  ///   CentreWidth  double        width of the central column (bisected by the axis)
  ///   SideWidths   List<double>  widths of the side columns, from the axis outward (mirrored)
  ///   RowDepths    List<double>  depths of the rows, south to north
  ///   Wall         double        wall thickness (default 2 = two Vicentine feet)
  /// Outputs
  ///   Grid   text state for Stage 2
  ///   Cells  the grid rectangles, row by row (south row first, west to east)
  /// </summary>
  private void RunScript(
		double CentreWidth,
		List<double> SideWidths,
		List<double> RowDepths,
		double Wall,
		ref object Grid,
		ref object Cells)
  {
    double centre = CentreWidth > 0 ? CentreWidth : 16;
    var sides = (SideWidths != null) ? SideWidths.Where(v => v > 0).ToList() : new List<double>();
    var rows = (RowDepths != null) ? RowDepths.Where(v => v > 0).ToList() : new List<double>();
    if (rows.Count == 0) rows = new List<double> { 16 };

    var st = new PGState();
    st.Stage = 1;
    st.Label = "-";
    st.Wall = Wall > 0 ? Wall : 2.0;

    // columns west -> east: mirrored side widths, centre, side widths
    var cols = new List<double>();
    for (int i = sides.Count - 1; i >= 0; i--) cols.Add(sides[i]);
    cols.Add(centre);
    cols.AddRange(sides);
    st.Cols = cols;
    st.Rows = rows;

    var cells = new List<Rectangle3d>();
    for (int r = 0; r < st.N; r++)
      for (int c = 0; c < st.Cols.Count; c++)
        cells.Add(st.CellRect(c, c, r, r));

    Grid = st.Serialize();
    Cells = cells;
  }

  // =====================================================================
  //  PALLADIAN-GRAMMAR STATE  (Stage 1 subset)
  //  The grid is passed to Stage 2 as plain text so that separate script
  //  components can exchange it without sharing compiled types.
  //  Units: 1 = one Vicentine foot (wall = 2 feet).
  // =====================================================================
  public class PGState
  {
    public int Stage = 0;
    public string Label = "-";
    public double Wall = 2.0;
    public List<double> Cols = new List<double>();   // full list, west -> east (symmetric)
    public List<double> Rows = new List<double>();   // south -> north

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
      for (int j = 0; j < Rows.Count; j++) 
      {
        ys.Add(new Interval(y, y + Rows[j]));
        y += Rows[j] + Wall; 
      }
      return ys;
    }

    public Rectangle3d CellRect(int c0, int c1, int r0, int r1)
    {
      var xs = ColX(); var ys = RowY();
      return new Rectangle3d(Plane.WorldXY, new Interval(xs[c0].Min, xs[c1].Max), new Interval(ys[r0].Min, ys[r1].Max));
    }

    // Text format read by Stage 2. No spaces exist yet at Stage 1, so the
    // "spaces=" line is written empty.
    public string Serialize()
    {
      var sb = new StringBuilder();
      sb.AppendLine("PALLADIAN_GRAMMAR");
      sb.AppendLine("stage=" + Stage);
      sb.AppendLine("label=" + Label);
      sb.AppendLine("wall=" + Wall.ToString("R", CI));
      sb.AppendLine("cols=" + string.Join(";", Cols.Select(v => v.ToString("R", CI))));
      sb.AppendLine("rows=" + string.Join(";", Rows.Select(v => v.ToString("R", CI))));
      sb.AppendLine("spaces=");
      return sb.ToString();
    }
  }
  // ======================= end state =============================
}
