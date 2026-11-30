namespace MojaveGodot;

public partial class PieChart : Control {

    // ----- // ----- // Variables // ----- // ----- //

    // Constants //

    private const float start_angle = -90f;
    private const int points_per_circle = 64;
    private const float border_percentage = 0.05f;
    private const float donut_percentage = 0.6f;

    // Private Variables //

    private List<Color> slice_colours = [];
    private List<int> values = [];
    private Color border_colour = new Color("#00000087");

    private float radius, start_angle_rads, border_thickness;
    private float outer_radius, inner_radius;
    private Godot.Vector2 center;

    // ----- // ----- // Instantiation // ----- // ----- //

    public override void _Ready() {
        PrecomputeValues();
    }

    private void PrecomputeValues() {
        
        center = Size / 2f;
        radius = Mathf.Min(Size.X, Size.Y) / 2f;
        start_angle_rads = Mathf.DegToRad(start_angle);
        border_thickness = border_percentage * radius;

        float half_border = border_thickness / 2f;
        outer_radius = radius - half_border;
        inner_radius = donut_percentage * radius + half_border;
    }

    // ----- // ----- // Update Values // ----- // ----- //

    public void Update(Dictionary<Player, int> territory_share) {
        values = [.. territory_share.Values];
        GenerateColours(territory_share);
        QueueRedraw();
    }

    private void GenerateColours(Dictionary<Player, int> territory_share) {
        slice_colours = [];
        foreach (Player player in territory_share.Keys)
            slice_colours.Add(new Color(player.colour));
    }

    // ----- // ----- // Rendering // ----- // ----- //

    public override void _Draw() {

		int total = SumValues();
		if (total == 0 || slice_colours.Count == 0) return;
		float current_angle = start_angle_rads;

		for (int i = 0; i < values.Count; i++) {
			
            float val = values[i];
			if (val <= 0f) 
                continue;

			float sweep = Mathf.Tau * val / total;
			DrawColoredPolygon(BuildSlice(current_angle, sweep), slice_colours[i % slice_colours.Count]);
			current_angle += sweep;
		}

        int border_points = points_per_circle * 2;
        DrawArc(center, outer_radius, 0f, Mathf.Tau, border_points, border_colour, border_thickness, true);
        DrawArc(center, inner_radius, 0f, Mathf.Tau, border_points, border_colour, border_thickness, true);
	}

    private int SumValues() {
        int total = 0;
        foreach (int v in values) total += v;
        return total <= 0 ? 0 : total;
    }

    private Godot.Vector2 PointAt(float _angle, float _radius) => center + new Godot.Vector2(Mathf.Cos(_angle), Mathf.Sin(_angle)) * _radius;

    private Godot.Vector2[] BuildSlice(float from_angle, float sweep) {
        int steps = Mathf.Max(2, (int)Mathf.Ceil(points_per_circle * sweep / Mathf.Tau));
        List<Godot.Vector2> points = new List<Godot.Vector2>();

        for (int s = 0; s <= steps; s++)
            points.Add(PointAt(from_angle + sweep * s / steps, outer_radius));

        for (int s = steps; s >= 0; s--)
            points.Add(PointAt(from_angle + sweep * s / steps, inner_radius));

        return [.. points];
    }
}