namespace MojaveGodot;

public partial class MainMenu : Control {

    [Export] public Control Title;

    [ExportGroup("Menu Controls")] 
	[Export] public Control MainMenuControl;
	[Export] public Control SettingsControl;
    [Export] public Control ControlsControl;
    [Export] public Control InformationControl;
    [Export] public GameLobby LobbyControl;

    [ExportGroup("Buttons")]
	[Export] public Button LobbyButton;
	[Export] public Button SettingsButton;
	[Export] public Button ControlsButton;
    [Export] public Button InformationButton;
    [Export] public Button QuitButton;

	private const string LOBBY_SCENE = "res://Scenes/game_lobby.tscn";

	public override void _Ready() {
		GameSettings.Load();
        OpenMainMenu();
        SetupButtons();
	}

	private void SetupButtons() {
        LobbyButton.Pressed += OpenLobby;
		SettingsButton.Pressed += OpenSettings;
        ControlsButton.Pressed += OpenControls;
        InformationButton.Pressed += OpenInformation;
        QuitButton.Pressed += () => GetTree().Quit();
        LobbyControl.SetupBackButton(OpenMainMenu);
    }

	// ----- // Menu Toggling // ----- //

	private void CloseMenus() {
        Title.Visible = false;
        SettingsControl.Visible = false;
		MainMenuControl.Visible = false;
        InformationControl.Visible = false;
		LobbyControl.Visible = false;
		ControlsControl.Visible = false;
    }

	private void OpenMainMenu() {
        CloseMenus();
        MainMenuControl.Visible = true;
        Title.Visible = true;
    }

	private void OpenLobby() {
		CloseMenus();
        LobbyControl.Visible = true;
	}

	private void OpenSettings() {
        CloseMenus();
        SettingsControl.Visible = true;
	}

	private void OpenInformation() {
        CloseMenus();
        InformationControl.Visible = true;
	}

	private void OpenControls() {
        CloseMenus();
        ControlsControl.Visible = true;
    }
}
