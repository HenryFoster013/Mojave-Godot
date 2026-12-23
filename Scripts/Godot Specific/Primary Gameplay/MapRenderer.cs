namespace MojaveGodot;

public abstract partial class MapRenderer : Node {

	private Texture2D colour_map_texture;
	private Texture2D background_texture;
	private Texture2D overlay_texture;
	private Texture2D highlight_overlay_texture;

	protected LabelManager label_manager;
	protected GameMaster game_master;
	protected ShaderMaterial shader_material;
	protected List<ShaderMaterial> region_shaders = new();

	public List<Territory> territory_order = new();
	protected Territory selected_cache;
	protected Player highlighted_player;
	protected Image colour_map_image;

	protected ImageTexture id_map;
	protected ImageTexture owner_lut;
	protected ImageTexture region_lut;
	protected ImageTexture highlight_lut;

	protected Image _ownerImage;
	protected Image _highlightImage;

	private bool _region_mode = false;
	public bool region_mode {
		get => _region_mode;
		set {
			_region_mode = value;
			label_manager.region_mode = value;
			foreach (ShaderMaterial shader in region_shaders)
				shader.SetShaderParameter("region_mode", value ? 1 : 0);
			SetHighlights();
		}
	}

	// ----- // START // ----- //

	public bool LoadBoard(string board_path) {
		colour_map_texture = LoadBoardTexture($"{board_path}/Colour_Map.png");
		background_texture = LoadBoardTexture($"{board_path}/BG.png");
		overlay_texture = LoadBoardTexture($"{board_path}/Overlay.png");
		highlight_overlay_texture = LoadBoardTexture($"{board_path}/Overlay_Highlight.png");
		
		if (colour_map_texture == null || background_texture == null ||
			overlay_texture == null || highlight_overlay_texture == null)
			return false;

		shader_material = GetShaderMaterial();
		return shader_material != null;
	}

	private static Texture2D LoadBoardTexture(string path) {
		Texture2D texture = ResourceLoader.Load<Texture2D>(path);
		if (texture == null)
			GD.PushError($"Board texture could not be loaded: '{path}'.");
		return texture;
	}

	public virtual void Setup(GameMaster _game_master, LabelManager _label_manager) {
		game_master = _game_master;
		label_manager = _label_manager;

		colour_map_image = colour_map_texture.GetImage();
		colour_map_image.Decompress();
		region_shaders.Add(shader_material);

		SetRenderOrder();
		BuildIdMap();
		BuildOwnerLut();
		BuildRegionLut();
		BuildHighlightLut();
		SetupShader();
		AdditionalSetup();
	}

	protected abstract ShaderMaterial GetShaderMaterial();
	public abstract Territory GetTerritoryAtCoords(Godot.Vector2 world_pos);

	// ----- // BUILDING LUTs // ----- //

	private void SetRenderOrder() {
		int render_order = 0;
		foreach (var territory in game_master.Territories.Values) {
			territory_order.Add(territory);
			territory.render_order = render_order;
			render_order++;
			territory.OnTerritoryOwnerChanged += RefreshOwnership;
		}
		foreach (var region in game_master.Regions.Values) {
			region.OnCompletionChanged += SetHighlights;
		}
	}

	private void BuildIdMap() {
		if (colour_map_texture == null) return;

		Image sourceImg = colour_map_texture.GetImage();
		sourceImg.Decompress();
		int width = sourceImg.GetWidth();
		int height = sourceImg.GetHeight();

		Image idImg = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);

		var colorToIndex = new Dictionary<string, int>();
		for (int i = 0; i < territory_order.Count; i++)
			colorToIndex[territory_order[i].map_colour] = i;

		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				Color c = sourceImg.GetPixel(x, y);
				bool isBlack = c.R < 0.01f && c.G < 0.01f && c.B < 0.01f;
				if (!isBlack && c.A > 0.01f && colorToIndex.TryGetValue(FormatColour(c), out int index)) {
					float val = (index + 0.5f) / 255.0f;
					idImg.SetPixel(x, y, new Color(val, 0, 0, 1.0f));
				} else {
					idImg.SetPixel(x, y, new Color(0, 0, 0, 0));
				}
			}
		}

		id_map = ImageTexture.CreateFromImage(idImg);
	}

	private void BuildOwnerLut() {
		_ownerImage = Image.CreateEmpty(territory_order.Count, 1, false, Image.Format.Rgba8);
		for (int i = 0; i < territory_order.Count; i++) {
			var owner = territory_order[i].Owner;
			_ownerImage.SetPixel(i, 0, owner != null ? Color.FromHtml(owner.colour) : Colors.WebGray);
		}
		owner_lut = ImageTexture.CreateFromImage(_ownerImage);
	}

	private void BuildRegionLut() {
		var img = Image.CreateEmpty(territory_order.Count, 1, false, Image.Format.Rgba8);
		for (int i = 0; i < territory_order.Count; i++) {
			var region = territory_order[i].region;
			img.SetPixel(i, 0, region != null ? Color.FromHtml(region.colour) : Colors.WebGray);
		}
		region_lut = ImageTexture.CreateFromImage(img);
	}

	private void BuildHighlightLut() {
		_highlightImage = Image.CreateEmpty(territory_order.Count, 1, false, Image.Format.Rf);
		for (int i = 0; i < territory_order.Count; i++)
			_highlightImage.SetPixel(i, 0, new Color(0f, 0f, 0f, 1f));
		highlight_lut = ImageTexture.CreateFromImage(_highlightImage);
		SetHighlights();
	}

	private void SetupShader() {
		shader_material.SetShaderParameter("albedo_texture", background_texture);
		shader_material.SetShaderParameter("id_map", id_map);
		shader_material.SetShaderParameter("overlay", overlay_texture);
		shader_material.SetShaderParameter("highlight_overlay", highlight_overlay_texture);
		shader_material.SetShaderParameter("owner_lut", owner_lut);
		shader_material.SetShaderParameter("region_lut", region_lut);
		shader_material.SetShaderParameter("highlight_lut", highlight_lut);
		shader_material.SetShaderParameter("territory_count", territory_order.Count);
		shader_material.SetShaderParameter("region_mode", _region_mode ? 1 : 0);
	}

	protected abstract void AdditionalSetup();

	// ----- // LUT REFRESHING // ----- //

	private void RefreshOwnership(Territory territory, Player previous, Player current) => RefreshOwnership(territory);
	public void RefreshOwnership(Territory territory) {
		int index = territory.render_order;
		if (index < 0 || _ownerImage == null) return;
		_ownerImage.SetPixel(index, 0, territory.Owner != null ? Color.FromHtml(territory.Owner.colour) : Colors.WebGray);
		owner_lut.Update(_ownerImage);
		SetHighlights();
	}

	public void RefreshAllOwnership() {
		BuildOwnerLut();
		shader_material.SetShaderParameter("owner_lut", owner_lut);
		SetHighlights();
	}

	public void SetHighlights() {	

		if (selected_cache != null || highlighted_player != null) {

			for (int i = 0; i < territory_order.Count; i++)
				_highlightImage.SetPixel(i, 0, new Color(0f, 0f, 0f, 1f));
			
			if (highlighted_player != null) {
				foreach (Territory territory in game_master.GetPlayerTerritories(highlighted_player))
					_highlightImage.SetPixel(territory.render_order, 0, new Color(0.45f, 1f, 1f, 1f));
			}
		
			if (selected_cache != null) {
				_highlightImage.SetPixel(selected_cache.render_order, 0, new Color(0.8f, 1f, 1f, 1f));
				if (highlighted_player == null) {
					foreach (Territory territory in selected_cache.neighbours)
						_highlightImage.SetPixel(territory.render_order, 0, new Color(0.2f, 1f, 1f, 1f));
				}
			}
		}

		else {
			for (int i = 0; i < territory_order.Count; i++) {
				if (territory_order[i].region.complete)
					_highlightImage.SetPixel(i, 0, new Color(0.6f, 0f, 0f, 1f));
				else
					_highlightImage.SetPixel(i, 0, new Color(0.1f, 0f, 0f, 1f));
			}
		}
		
		highlight_lut.Update(_highlightImage);
		shader_material.SetShaderParameter("highlight_lut", highlight_lut);
	}

	public void SelectTerritory(Territory territory) {
		selected_cache = territory;
		SetHighlights();
	}

	public abstract void DrawArrowBetween(Territory start, Territory end);
	public abstract void ClearArrow();

	public void DisablePlayerHighlight() => HighlightPlayer(null);
	public void HighlightPlayer(Player player) {

		if(player != null)
			GD.Print($"Highlighted {player.name}.");
		else
			GD.Print("Disabled Highlight.");

		highlighted_player = player is BotPlayer ? null : player;
		SetHighlights();
	}

	protected string FormatColour(Color colour)
		=> "#" + colour.ToHtml(false).ToUpper();
		
}
