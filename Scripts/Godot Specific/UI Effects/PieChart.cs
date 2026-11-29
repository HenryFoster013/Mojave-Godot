namespace MojaveGodot;

public partial class PieChart : Control {

	private List<Color> slice_colours = [];
    private List<int> values = [];

    const float start_angle = -90f;
    const float points_per_circle = 32;

    public void Update(Dictionary<Player, int> territory_share) {
        values = [.. territory_share.Values];
        slice_colours = [];
        foreach (Player player in territory_share.Keys)
            slice_colours.Add(new Color(player.colour));
        QueueRedraw();
    }

    int SumValues() {
        int total = 0;
        foreach (int v in values) total += v;
        if (total <= 0) return 0;
        return total;
    }

	public override void _Draw() {

		int total = SumValues();

		Godot.Vector2 center = Size / 2f;
		float radius = Mathf.Min(Size.X, Size.Y) / 2f;
		float angle = Mathf.DegToRad(start_angle);

		for (int i = 0; i < values.Count; i++) {

            float val = (float)values[i];
			if (val <= 0f) continue;

			float sweep = Mathf.Tau * val / total;
			int steps = Mathf.Max(2, (int)(points_per_circle * sweep / Mathf.Tau));

			var pts = new Godot.Vector2[steps + 2];
			pts[0] = center;

			for (int s = 0; s <= steps; s++) {
				float a = angle + sweep * s / steps;
				pts[s + 1] = center + new Godot.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
			}

			DrawColoredPolygon(pts, slice_colours[i % slice_colours.Count]);
			angle += sweep;
		}
	}
}