using UnityEngine;
using UnityEngine.UI;

/// An invisible area that receives the mouse. Draws nothing.
[RequireComponent(typeof(CanvasRenderer))]
public class RaycastArea : Graphic
{
    protected override void OnPopulateMesh(VertexHelper vh) { vh.Clear(); }
}
