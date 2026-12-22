namespace MojaveGodot;

public partial class MainMenu : Control {

	[Export] public Control MainMenuControl;
	[Export] public Control SettingsMenu;
	[Export] public Button StartButton;
	[Export] public Button SettingsButton;
	[Export] public Button QuitButton;
	[Export] public Button SettingsBackButton;

	private const string LOBBY_SCENE = "res://Scenes/game_lobby.tscn";

	public override void _Ready() {
		GameSettings.Load();
		SettingsMenu.Visible = false;
		MainMenuControl.Visible = true;
		StartButton.Pressed += StartGame;
		SettingsButton.Pressed += OpenSettings;
		SettingsBackButton.Pressed += CloseSettings;
		QuitButton.Pressed += () => GetTree().Quit();
	}

	private void StartGame() {
		Error error = GetTree().ChangeSceneToFile(LOBBY_SCENE);
		if (error != Error.Ok)
			GD.PushError($"Could not open the lobby: {error}");
	}

	private void OpenSettings() {
		MainMenuControl.Visible = false;
		SettingsMenu.Visible = true;
	}

	private void CloseSettings() {
		SettingsMenu.Visible = false;
		MainMenuControl.Visible = true;
	}
}
