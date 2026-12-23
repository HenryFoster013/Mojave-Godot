using System.Text.Json;

namespace MojaveGodot;

public static class GameSettings {

	private const string PATH = "user://settings.json";
	private static bool loaded;

	public static string selected_board = "Mojave";

	public static void Load() {
		
		if (loaded) return;
		loaded = true;

		if (!FileAccess.FileExists(PATH))
			return;

		using FileAccess file = FileAccess.Open(PATH, FileAccess.ModeFlags.Read);
		if (file == null) {
			GD.PushError($"Could not open settings for reading: {FileAccess.GetOpenError()}");
			return;
		}

		string text = file.GetAsText();
		Error read_error = file.GetError();

		if (read_error != Error.Ok && read_error != Error.FileEof) {
			GD.PushError($"Could not read settings from {PATH}: {read_error}");
			return;
		}

		try {
			
			JsonObject settings = JsonNode.Parse(text) as JsonObject;
			
			if (settings?["fast_bots"] is not JsonValue fast_bots
				|| !fast_bots.TryGetValue(out bool fast)
				|| settings["show_turn_labels"] is not JsonValue turn_labels
				|| !turn_labels.TryGetValue(out bool show_labels)) {
				GD.PushError($"Invalid settings in {PATH}: expected fast_bots and show_turn_labels booleans.");
				return;
			}

			GodotUtils.FAST_BOTS = fast;
			GodotUtils.SHOW_NAME_TAG = show_labels;
			if (settings["selected_board"] != null) {
				if (settings["selected_board"] is JsonValue board
					&& board.TryGetValue(out string board_name)
					&& !string.IsNullOrWhiteSpace(board_name))
					selected_board = board_name;
				else
					GD.PushError($"Invalid selected_board in {PATH}: expected a non-empty string.");
			}
		}
		catch (JsonException error) {
			GD.PushError($"Could not parse settings in {PATH}: {error.Message}");
		}
	}

	public static bool Save() {

		using FileAccess file = FileAccess.Open(PATH, FileAccess.ModeFlags.Write);
		
		if (file == null) {
			GD.PushError($"Could not open settings for writing: {FileAccess.GetOpenError()}");
			return false;
		}

		JsonObject settings = new() {
			["fast_bots"] = GodotUtils.FAST_BOTS,
			["show_turn_labels"] = GodotUtils.SHOW_NAME_TAG,
			["selected_board"] = selected_board,
		};

		if (!file.StoreString(settings.ToJsonString())) {
			GD.PushError($"Could not save settings to {PATH}: {file.GetError()}");
			return false;
		}

		file.Flush();
		if (file.GetError() != Error.Ok) {
			GD.PushError($"Could not flush settings to {PATH}: {file.GetError()}");
			return false;
		}

		return true;
	}
}
