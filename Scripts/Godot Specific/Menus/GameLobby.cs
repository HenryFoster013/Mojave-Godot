/*
    Have connections to the UI for making a lobby,
    have a back button
    have a confirm button that makes a game (check if there are 2+ players)
    have a list of players and be able to add both local players and bots, name them and set their colour
*/

namespace MojaveGodot;

public partial class GameLobby : Control {

	[ExportGroup(" - Buttons - ")]
	[Export] public Button BackButton;
	[Export] public Button ConfirmButton;
	[Export] public Button AddLocalButton;
	[Export] public Button AddBotButton;
	[Export] public CheckBox FastBotsToggle;
	[Export] public CheckBox TurnLabelsToggle;
	[Export] public OptionButton MapOption;
	[ExportGroup(" - Player Form - ")]
	[Export] public LineEdit NameInput;
	[Export] public OptionButton ColourOption;
	[Export] public Font PlaceholderFont;
	[ExportGroup(" - Player List - ")]
	[Export] public VBoxContainer PlayerList;
	[Export] public Label MessageLabel;
	[Export] public PackedScene PlayerRowScene;

	const string GAME_SCENE = "res://Scenes/base_game.tscn";
	const string MENU_SCENE = "res://Scenes/main_menu.tscn";
	const int MIN_PLAYERS = 2;
	const string BOARD_PATH = "res://Data/Board";

	static readonly (string Name, string Hex)[] PALETTE = [
		("Sand Yellow", COLOUR_SAND_YELLOW),
		("Arizona Gold", COLOUR_ARIZONA_GOLD),
		("Nuclear Green", COLOUR_NUCLEAR_GREEN),
		("Forest Green", COLOUR_MUTANT_GREEN),
		("Quantum Blue", COLOUR_QUANTUM_BLUE),
		("Ocean Blue", COLOUR_VAULT_BLUE),
		("Royal Purple", COLOUR_NIGHTSKIN_PURPLE),
		("Madre Rhubarb", COLOUR_MADRE_RHUBARB),
		("Blood Red", COLOUR_LEGION_RED),
		("Dusky Orange", COLOUR_MOJAVE_ORANGE),
	];

	private readonly List<PlayerSetup> players = [];
	public static IReadOnlyList<PlayerSetup> selected_players { get; private set; }
	public static string selected_board { get; private set; }

	// ----- // SETUP // ----- //

	public override void _Ready() {
		GameSettings.Load();
		BackButton.Pressed += OnBackPressed;
		ConfirmButton.Pressed += OnConfirmPressed;
		AddLocalButton.Pressed += () => AddPlayer(PlayerType.LOCAL);
		AddBotButton.Pressed += () => AddPlayer(PlayerType.BOT);
		FastBotsToggle.ButtonPressed = GodotUtils.FAST_BOTS;
		TurnLabelsToggle.ButtonPressed = GodotUtils.SHOW_NAME_TAG;
		FastBotsToggle.Toggled += enabled => {GodotUtils.FAST_BOTS = enabled;};
		TurnLabelsToggle.Toggled += enabled => {GodotUtils.SHOW_NAME_TAG = enabled;};
		NameInput.TextChanged += UpdateNameFont;
		UpdateNameFont(NameInput.Text);
		RefreshLobby();
		SetupMapOptions();
		MapOption.ItemSelected += OnMapSelected;
	}

	// ----- // BUTTONS // ----- //

	private void OnBackPressed() {
		Error error = GetTree().ChangeSceneToFile(MENU_SCENE);
		if (error != Error.Ok) GD.PushError($"Could not open the main menu: {error}");
	}

	private void OnConfirmPressed() {
		if (MapOption.Selected < 0) {
			ShowMessage("No board is available to start.");
			return;
		}
		if (players.Count < MIN_PLAYERS) {
			ShowMessage($"Need at least {MIN_PLAYERS} players to start.");
			return;
		}
		StartGame();
	}

	private void StartGame() {
		selected_board = MapOption.GetItemText(MapOption.Selected);
		selected_players = players.ToList();
		GetTree().ChangeSceneToFile(GAME_SCENE);
	}

	// ----- // PLAYERS // ----- //

	private void AddPlayer(PlayerType type) {
		if (ColourOption.ItemCount == 0)
			return;

		string name = NameInput.Text.Trim();
		if (name.Length == 0)
			name = $"{(type == PlayerType.BOT ? "Bot" : "Player")} {players.Count + 1}";

		string colour = PALETTE[ColourOption.GetSelectedId()].Hex;
		players.Add(new PlayerSetup(name, colour, type));
		NameInput.Text = string.Empty;
		UpdateNameFont(NameInput.Text);
		RefreshLobby();
	}

	private void UpdateNameFont(string text) {
		if (string.IsNullOrEmpty(text))
			NameInput.AddThemeFontOverride("font", PlaceholderFont);
		else
			NameInput.RemoveThemeFontOverride("font");
	}

	private void MovePlayer(int from, int to) {
		if (to < 0 || to >= players.Count)
			return;
		(players[from], players[to]) = (players[to], players[from]);
		RefreshLobby();
	}

	private void RemovePlayer(int index) {
		players.RemoveAt(index);
		RefreshLobby();
	}

	private void TogglePlayerType(int index) {
		PlayerSetup player = players[index];
		players[index] = player with {
			Type = player.Type == PlayerType.BOT ? PlayerType.LOCAL : PlayerType.BOT,
		};
		RefreshPlayerRows();
	}

	// ----- // UI // ----- //

	private void SetupMapOptions() {
		MapOption.Clear();
		using DirAccess directory = DirAccess.Open(BOARD_PATH);
		if (directory == null) {
			GD.PushError($"Could not open board folder '{BOARD_PATH}': {DirAccess.GetOpenError()}");
			MapOption.Disabled = true;
			ShowMessage("Could not open the board folder.");
			return;
		}

		string[] boards = directory.GetDirectories();
		Array.Sort(boards, StringComparer.Ordinal);
		int selected_index = -1;
		for (int i = 0; i < boards.Length; i++) {
			MapOption.AddItem(boards[i]);
			if (boards[i] == GameSettings.selected_board)
				selected_index = i;
		}
		if (boards.Length == 0) {
			MapOption.Disabled = true;
			ShowMessage("No board folders were found.");
			return;
		}
		if (selected_index < 0) {
			selected_index = Array.IndexOf(boards, "Mojave");
			if (selected_index < 0)
				selected_index = 0;
			GD.PushWarning($"Saved board '{GameSettings.selected_board}' was not found; using '{boards[selected_index]}'.");
			ShowMessage($"Saved board '{GameSettings.selected_board}' was not found. Select a map.");
		}
		MapOption.Select(selected_index);
	}

	private void OnMapSelected(long index) {
		GameSettings.selected_board = MapOption.GetItemText((int)index);
		if (!GameSettings.Save())
			ShowMessage("Could not save the selected map.");
		else
			MessageLabel.Text = string.Empty;
	}

	private void RefreshLobby() {
		MessageLabel.Text = string.Empty;
		RefreshColourOptions();
		RefreshPlayerRows();

		bool palette_full = ColourOption.ItemCount == 0;
		AddLocalButton.Disabled = palette_full;
		AddBotButton.Disabled = palette_full;
	}

	private void RefreshColourOptions() {
		ColourOption.Clear();
		for (int i = 0; i < PALETTE.Length; i++) {
			var (colour_name, hex) = PALETTE[i];
			if (players.Any(player => player.Colour == hex))
				continue;
			ColourOption.AddIconItem(Swatch(hex), colour_name, i);
		}
		ColourOption.Disabled = ColourOption.ItemCount == 0;
		if (ColourOption.Disabled) {
			ColourOption.Text = "N/A";
			ColourOption.Icon = null;
			ColourOption.AddThemeColorOverride("font_disabled_color", new Color(0.75f, 0.75f, 0.75f));
		}
		else {
			ColourOption.RemoveThemeColorOverride("font_disabled_color");
			ColourOption.Select(0);
		}
	}

	private void RefreshPlayerRows() {
		foreach (Node child in PlayerList.GetChildren()) {
			PlayerList.RemoveChild(child);
			child.QueueFree();
		}
		for (int i = 0; i < players.Count; i++)
			BuildPlayerRow(i);
	}

	private void BuildPlayerRow(int index) {
			LobbyPlayer row = PlayerRowScene.Instantiate<LobbyPlayer>();
			PlayerList.AddChild(row);
			row.Render(players[index], index > 0, index < players.Count - 1);
			row.MoveUpRequested += () => MovePlayer(index, index - 1);
			row.MoveDownRequested += () => MovePlayer(index, index + 1);
			row.RemoveRequested += () => RemovePlayer(index);
			row.TypeChangeRequested += () => TogglePlayerType(index);
	}

	private void ShowMessage(string text) {
		GD.Print(text);
		MessageLabel.Text = text;
	}

	private static ImageTexture Swatch(string hex) {
		Image image = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8);
		image.Fill(Color.FromHtml(hex));
		return ImageTexture.CreateFromImage(image);
	}
}