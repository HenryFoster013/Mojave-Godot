namespace MojaveGodot;

public partial class LobbyPlayer : HBoxContainer {

	[Export] public ColorRect ColourSwatch;
	[Export] public Label NameLabel;
	[Export] public Label TypeLabel;
	[Export] public Button UpButton;
	[Export] public Button DownButton;
	[Export] public Button RemoveButton;

	public event Action MoveUpRequested;
	public event Action MoveDownRequested;
	public event Action RemoveRequested;

	public override void _Ready() {
		UpButton.Pressed += () => MoveUpRequested?.Invoke();
		DownButton.Pressed += () => MoveDownRequested?.Invoke();
		RemoveButton.Pressed += () => RemoveRequested?.Invoke();
	}

	public void Render(PlayerSetup player, bool can_move_up, bool can_move_down) {
		ColourSwatch.Color = Color.FromHtml(player.Colour);
		NameLabel.Text = player.Name;
		TypeLabel.Text = player.Type == PlayerType.BOT ? "Bot" : "Local";
		UpButton.Disabled = !can_move_up;
		DownButton.Disabled = !can_move_down;
	}
}
