namespace MojaveGodot;

[Tool]
public partial class ArrowRenderer3D : MeshInstance3D {
	
	[ExportGroup("Body")]
	[Export] public float Width = 0.05f;
	[Export] public float VerticalOffset = 0.1f;

	[ExportGroup("Head")]
	[Export] public float HeadLength = 0.1f;
	[Export] public float HeadWidth = 0.1f;

	[ExportGroup("Shader")]
	[Export] public Shader ArrowShader;

	[ExportGroup("Testing")]
	[Export] public Godot.Vector3[] TestPoints;

	[ExportToolButton("Draw")] public Callable DrawButton => Callable.From(TestDraw);
	[ExportToolButton("Clear")] public Callable ClearButton => Callable.From(ClearArrow);

	private const float NO_EDGE = 1000f;
	private const int RENDER_PRIORITY = 100;

	private ShaderMaterial _mat;
	private List<Godot.Vector3> verts = new();
	private List<Godot.Vector2> uvs = new();
	private List<Godot.Vector2> uvs2 = new();
	private List<int> indices = new();

	// ----- // START // ----- //

	public override void _Ready() {
		CastShadow = ShadowCastingSetting.Off;
		EnsureMaterial();
		ClearArrow();
	}

	public void TestDraw() => Draw(TestPoints.ToList());

	private void EnsureMaterial() {
			
	}

	// ----- // DRAW // ----- //

	public void Draw(List<Godot.Vector3> waypoints) {

		if (waypoints.Count < 2) return;

		_mat = new ShaderMaterial {Shader = ArrowShader, RenderPriority = RENDER_PRIORITY};

		verts.Clear();
		uvs.Clear();
		uvs2.Clear();
		indices.Clear();

		List<Godot.Vector2> flattened_points = waypoints.Select(p => new Godot.Vector2(p.X, p.Z)).ToList();
		List<Godot.Vector2> headless_points = TrimTip(flattened_points, HeadLength);

		AppendShafts(headless_points);
		if(waypoints.Count > 2) // Needs more than one quad
			MergeShafts();
		AppendHead(headless_points[^1], flattened_points[^1]);

		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV]  = uvs.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV2] = uvs2.ToArray();
		arrays[(int)Mesh.ArrayType.Index]  = indices.ToArray();

		var array_mesh = new ArrayMesh();
		array_mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		array_mesh.SurfaceSetMaterial(0, _mat);
		Mesh = array_mesh;
	}

	public void ClearArrow() => Mesh = null;

	// ----- // HELPERS // ----- //

	private Godot.Vector3 ThreeDimensional(Godot.Vector2 p) => new Godot.Vector3(p.X, VerticalOffset, p.Y);
	private Godot.Vector2 TwoDimensional(Godot.Vector3 p) => new Godot.Vector2(p.X, p.Z);
	private Godot.Vector2 PerpendicularTo(Godot.Vector2 dir) => new Godot.Vector2(-dir.Y, dir.X);

	private static float DistToLine(Godot.Vector2 p, Godot.Vector2 a, Godot.Vector2 b) {
		Godot.Vector2 ab = b - a;
		return Mathf.Abs(ab.Cross(p - a)) / ab.Length();
	}

	// ----- // MESH BUILDING // ----- //

	private void DrawTriangle(int index_a, int index_b, int index_c) {
		indices.AddRange(new[] { index_a, index_b, index_c });
	}

	private int AddVertex(Godot.Vector2 p, Godot.Vector2 side_dist, float base_dist) {
		verts.Add(ThreeDimensional(p));
		uvs.Add(side_dist);
		uvs2.Add(new Godot.Vector2(base_dist, 0f));
		return verts.Count - 1;
	}

	// First iteration, adding the quad shafts //

	private void AppendShafts(List<Godot.Vector2> polyline) {

		for (int i = 0; i < polyline.Count - 1; i++) {
			Godot.Vector2 a = polyline[i];
			Godot.Vector2 b = polyline[i + 1];
			Godot.Vector2 right = PerpendicularTo((b - a).Normalized()) * Width * 0.5f;

			int _base = verts.Count;

			// "Left" verts sit on the left edge (distance 0) and are `Width` from the right edge, and vice versa.
			// Moving a vertex along its edge line in MergeShafts keeps these values exactly correct.
			var on_left  = new Godot.Vector2(0f, Width);
			var on_right = new Godot.Vector2(Width, 0f);

			AddVertex(a - right, on_left,  NO_EDGE);
			AddVertex(a + right, on_right, NO_EDGE);
			AddVertex(b - right, on_left,  NO_EDGE);
			AddVertex(b + right, on_right, NO_EDGE);

			DrawTriangle(_base, _base + 1, _base + 2);
			DrawTriangle(_base + 1, _base + 2, _base + 3);
		}
	}

	// Second iteration, connecting the shafts //

	private void MergeShafts() {

		int quad_count = verts.Count / 4;

		GD.Print($"Quad count: {quad_count}");

		// a/b are the two end verts of the first quad and x/y are the two start verts of the connecting quad
		int a_index = -1;
		int b_index = -1;
		int x_index = -1;
		int y_index = -1;

		for (int quad = 0; quad < quad_count - 1; quad++) {

			a_index = quad * 4 + 2;
			b_index = quad * 4 + 3;
			x_index = quad * 4 + 4;
			y_index = quad * 4 + 5;

			GD.Print($"Quads {quad} and {quad + 1} combining edges...");

			CheckJoin(a_index, x_index, b_index, y_index, false);
		}
	}

	private void CheckJoin(int a_index, int x_index, int b_index, int y_index, bool second_attempt) {

		Godot.Vector2 a_start = TwoDimensional(verts[a_index - 2]);
		Godot.Vector2 a_end = TwoDimensional(verts[a_index]);
		Godot.Vector2 x_start = TwoDimensional(verts[x_index]);
		Godot.Vector2 x_end = TwoDimensional(verts[x_index + 2]);

		Godot.Vector2 a_vec = a_end - a_start;
		Godot.Vector2 x_vec = x_end - x_start;
		float cross = a_vec.Cross(x_vec);
		Godot.Vector2 a_x = x_start - a_start;

		GD.Print($"a_start: {a_start}, a_end: {a_end}");
		GD.Print($"x_start: {x_start}, x_end: {x_end}");

		if (Mathf.IsZeroApprox(cross)) return;

		float t = a_x.Cross(x_vec) / cross;
		float u = a_x.Cross(a_vec) / cross;

		if (t >= 0f && t <= 1f && u >= 0f && u <= 1f) {
			GD.Print("Intersection found. Merging!");
			Godot.Vector3 intersection_point = ThreeDimensional(a_start + t * a_vec);
			verts[a_index] = intersection_point;
			verts[x_index] = intersection_point;
			DrawTriangle(a_index, b_index, y_index);
		}
		else {
			if(second_attempt) {
				GD.Print("Merge Failed twice, ABORT!");
				return;
			}
			GD.Print("Merge Failed, Handing over!");
			CheckJoin(b_index, y_index, a_index, x_index, true);
		}
	}

	// Third iteration, adding the triangular head //

	private List<Godot.Vector2> TrimTip(List<Godot.Vector2> polyline, float trim_length) {
		var   trimmed   = new List<Godot.Vector2>(polyline);
		float remaining = trim_length;

		while (trimmed.Count > 1) {
			float seg = trimmed[^1].DistanceTo(trimmed[^2]);

			if (seg <= remaining) {
				remaining -= seg;
				trimmed.RemoveAt(trimmed.Count - 1);
			}
			else {
				Godot.Vector2 dir = (trimmed[^1] - trimmed[^2]).Normalized();
				trimmed[^1] -= dir * remaining;
				break;
			}
		}

		return trimmed;
	}

	private void AppendHead(Godot.Vector2 base_center, Godot.Vector2 tip) {
		Godot.Vector2 axis = tip - base_center;
		float length = axis.Length();
		if (length < 0.0001f) return;

		Godot.Vector2 side = PerpendicularTo(axis / length);
		float head_half  = HeadWidth * 0.5f;
		float shaft_half = Width * 0.5f;

		float inner_half = shaft_half - Mathf.Min(OutlineWidth, shaft_half);

		Godot.Vector2 corner_l = base_center - side * head_half;
		Godot.Vector2 corner_r = base_center + side * head_half;
		Godot.Vector2 inner_l  = base_center - side * inner_half;
		Godot.Vector2 inner_r  = base_center + side * inner_half;

		Godot.Vector2 SideDist(Godot.Vector2 p) => new Godot.Vector2(DistToLine(p, tip, corner_l), DistToLine(p, tip, corner_r));

		void Tri(Godot.Vector2 p0, float b0, Godot.Vector2 p1, float b1, Godot.Vector2 p2, float b2) {
			int i = verts.Count;
			AddVertex(p0, SideDist(p0), b0);
			AddVertex(p1, SideDist(p1), b1);
			AddVertex(p2, SideDist(p2), b2);
			DrawTriangle(i, i + 1, i + 2);
		}

		Tri(tip, length,  corner_l, 0f,      inner_l, 0f);
		Tri(tip, NO_EDGE, inner_l,  NO_EDGE, inner_r, NO_EDGE);
		Tri(tip, length,  inner_r,  0f,      corner_r, 0f);
	}
}