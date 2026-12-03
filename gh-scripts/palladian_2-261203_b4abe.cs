namespace ScriptParasite.Component261203_b4abe;

// Grasshopper Script Instance -- draws a rectangle centred on the origin
#region Usings
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
#endregion

public abstract class Script_Instance : GH_ScriptInstance
{

    struct Cell
    {
        
    }
    
    private void RunScript(
		double A,
		double B,
		double C,
		double D,
		double E,
		double F,
		double WallThickness,
		ref object b)
    {
        double [] columnWidth = {A, B, C, B, A};
        double [] rowWidth = {D, E, F};

        Console.WriteLine(columnWidth[2]);

        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                
            }
        }
    }
}
