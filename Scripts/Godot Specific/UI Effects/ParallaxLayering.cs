namespace MojaveGodot;

public partial class ParallaxLayering : Node {

	[Export] public Control[] Layers;
	[Export] public float[] LayerDistances;

	private Godot.Vector2[] initial_positions;

	const float EXAGGERATION = 0.01f;

	public override void _Ready() {
		SetInitialPositions();
		MoveLayers();
	}

	private void SetInitialPositions() {
		initial_positions = new Godot.Vector2[Layers.Length];
		for (int i = 0; i < Layers.Length; i++)
			initial_positions[i] = Layers[i].Position;
	}

	public override void _Process(double delta) {
		MoveLayers();
	}

	private void MoveLayers() {
		Viewport viewport = GetViewport();
		Godot.Vector2 centre = viewport.GetVisibleRect().Size / 2f;
		Godot.Vector2 mouseOffset = viewport.GetMousePosition() - centre;
		int count = Math.Min(initial_positions.Length, LayerDistances.Length);
		for (int i = 0; i < count; i++) 
			Layers[i].Position = initial_positions[i] + mouseOffset * LayerDistances[i] * EXAGGERATION;
	}
}
