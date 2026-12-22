namespace Mojave;

public class GameManager {

	public State game_state { get; private set; }
	private SubTurn _sub_turn;
	public SubTurn sub_turn {
		get => _sub_turn;
		private set {
			_sub_turn = value;
			OnSubTurnChanged?.Invoke();
		}
	}
	private static readonly Random random = new Random();

	public int current_player_turn { get; private set; }
	public int total_turn { get; private set; }
	private List<Player> players = [];
	public Player current_player => current_player_turn > -1 && current_player_turn < players.Count? players[current_player_turn] : null;

	private readonly Dictionary<Player, HashSet<Territory>> player_territories = [];
	private HashSet<Territory> free_territories;
	private Territory pending_conquest_from;
	private Territory pending_conquest_to;

    private readonly Dictionary<string, Territory> territories = [];
    private readonly Dictionary<string, Territory> territories_id = [];
	private readonly Dictionary<string, Region> regions = [];

	public IReadOnlyDictionary<string, Territory> Territories => territories;
	public IReadOnlyDictionary<string, Territory> Territories_ID => territories_id;
	public IReadOnlyDictionary<string, Region> Regions => regions;

	public event Action OnUIUpdate;
	public event Action OnClaimancy;
	public event Action OnInitialPlacement;
	public event Action OnPrimary;
	public event Action OnClaimantsTurn;
	public event Action OnInitialPlacementTurn;
	public event Action OnPrimaryTurn;
	public event Action OnSubTurnChanged;
	public event Action<Territory, TerritoryChangeType> OnTerritoryCountChanged;
	public event Action<Territory, Territory> OnLocalConquestDivison;
	public event Action<Territory, Territory> OnBotActionStaged;
	public event Action OnBotActionCleared;
	public event Action<string> OnLog;

	internal void StageBotAction(Territory source, Territory target) => OnBotActionStaged?.Invoke(source, target);
	internal void ClearBotAction() => OnBotActionCleared?.Invoke();

	public bool local_turn => current_player.type == PlayerType.LOCAL;
	int init_placement_count, init_placement_max, init_base_troops, init_mult_troops;

	public int territories_per_troop { get; private set; }
	public string map_name { get; private set; }
	public string map_author { get; private set; }

	// ----- // SETUP // ----- //

	public void LoadJson(string json_text, IReadOnlyList<PlayerSetup> setups = null) {
		ResetBaseInfo();
		BuildMap(json_text);
		if (setups != null)
			GeneratePlayers(setups);
		else
			GenerateTestPlayers();
		ConsolidatePlayerIds();
	}

	private void ResetBaseInfo() {
		current_player_turn = -1;
		total_turn = -1;
		game_state = State.NULL;
		sub_turn = SubTurn.NULL;
		pending_conquest_from = null;
		pending_conquest_to = null;
	}

	private void GenerateTestPlayers() {
		players = [
            //new LocalPlayer(this, "Henry", COLOUR_LEGION_RED),
            new BotPlayer(this, "Chuck", COLOUR_LEGION_RED),
            new BotPlayer(this, "Thomas", COLOUR_QUANTUM_BLUE),
            new BotPlayer(this, "Andre", COLOUR_NUCLEAR_GREEN),
            new BotPlayer(this, "Arshia", COLOUR_SAND_YELLOW),
        ];

		OnLog?.Invoke("Test players created.");
	}

	private void GeneratePlayers(IReadOnlyList<PlayerSetup> setups) {
		players = [];
		foreach (PlayerSetup setup in setups) {
			if (setup.Type == PlayerType.BOT) players.Add(new BotPlayer(this, setup.Name, setup.Colour));
			else players.Add(new LocalPlayer(this, setup.Name, setup.Colour));
		}
		OnLog?.Invoke($"Lobby players created: {players.Count}.");
	}

	private void ConsolidatePlayerIds() {
		if (players.Count == 0)
			return;

		player_territories.Clear();
		free_territories = [.. territories.Values];
		
		for (int i = 0; i < players.Count; i++) {
			players[i].SetId(i);
			players[i].SetCurrency(0);
			player_territories[players[i]] = [];
		}
		OnLog?.Invoke($"Players consolidated: {players}");
	}

	public void KickStart() {
		ResetBaseInfo();
		StartClaimancy();
	}

	// ----- // MAP CREATION // ----- //

	private void BuildMap(string json_text) {
		var root = JsonNode.Parse(json_text)?.AsObject() ?? throw new Exception("MapManager: failed to parse map JSON.");
		FillData(root);
	}

	private void FillData(JsonObject root) {

		map_name = root["metadata"]?["name"]?.GetValue<string>() ?? "Unknown";
		map_author = root["metadata"]?["author"]?.GetValue<string>() ?? "Unknown";
		territories_per_troop = root["metadata"]?["territoriesPerTroop"]?.GetValue<int>() ?? DEFAULT_TERRITORIES_PER_TROOP;
		init_base_troops = root["metadata"]?["initialBaseTroops"]?.GetValue<int>() ?? DEFAULT_BASE_INIT_TROOPS;
		init_mult_troops = root["metadata"]?["initialTroopDeduction"]?.GetValue<int>() ?? DEFAULT_MULT_INIT_TROOPS;

		foreach (var entry in root["regions"].AsArray()) {
			var region = Region.FromJson(entry.AsObject());
			regions[region.id] = region;
		}

		foreach (var entry in root["territories"].AsArray()) {
			var territory = Territory.FromJson(entry.AsObject());
			territories[territory.map_colour] = territory;
			territories_id[territory.id] = territory;
		}

		foreach (var territory in territories.Values) {
			foreach (var neighbour_id in territory.neighbour_ids) {
				if (territories_id.TryGetValue(neighbour_id, out var neighbour))
					territory.AddNeighbour(neighbour);
				else
					throw new System.Exception($"MapLoader: territory '{territory.id}' references unknown neighbour '{neighbour_id}'.");
			}
		}

		foreach (var region in regions.Values) {
			foreach (var territory_id in region.territory_ids) {
				if (territories_id.TryGetValue(territory_id, out var territory)) {
					region.AddTerritory(territory);
					territory.SetRegion(region);
				}
				else
					throw new System.Exception($"MapLoader: region '{region.id}' references unknown territory '{territory_id}'.");
			}
			region.CheckCompletion();
		}
	}

    // ----- //  GENERIC FUNCTIONS // ----- //

    static int DiceRoll() => random.Next(0, 6) + 1;
    static int[] GetRolls(Territory territory, bool attacking) {

		int[] rolls = {0, 0, 0};

		if (attacking) {
			int working_troops = territory.troop_count - MIN_TROOPS;
			if (working_troops > 2) rolls[2] = DiceRoll();
			if (working_troops > 1) rolls[1] = DiceRoll();
			if (working_troops > 0) rolls[0] = DiceRoll();
		}
		else {
			if (territory.troop_count > 1) rolls[1] = DiceRoll();
			if(territory.troop_count > 0) rolls[0] = DiceRoll();
		}

		Array.Sort(rolls);
		Array.Reverse(rolls);
		return rolls;
	}

    static bool IsRollEmpty(int[] attacking, int[] defending, int position) {
		if (attacking[position] == 0 || defending[position] == 0)
			return true;
		return false;
	}

	bool ValidatePlayer(Player player) {
		if (player == null)
			return false;
		if (player != current_player)
			return false;
		return true;
	}

	// ----- // CLAIMANCY // ----- //

	void StartClaimancy() {
		total_turn = 0;
		OnLog?.Invoke("Starting Claimancy.");
		game_state = State.CLAIMANTS;
		OnClaimancy?.Invoke();
		LoadTurn();
	}

	private void ClaimTerritory(Player player, Territory territory) {
		SetTerritoryOwnership(player, territory);
		territory.SetTroops(MIN_TROOPS);
		OnTerritoryCountChanged?.Invoke(territory, TerritoryChangeType.CLAIM);
		OnLog?.Invoke($"{player.name} claimed {territory.name}.");
	}

	private void SetTerritoryOwnership(Player player, Territory territory){

		if (territory.Owner == null)
			free_territories.Remove(territory);
		else
			player_territories[territory.Owner].Remove(territory);
		
		territory.Owner = player;
		player_territories[player].Add(territory);
		territory.region?.CheckCompletion();
	}

	private bool AllClaimed() => free_territories.Count == 0;

	// ----- // INITIAL PLACEMENT // ----- //

	private void StartInitialPlacement(){
		total_turn = 0;
		current_player_turn = 0;
		init_placement_max = players.Count * Math.Max(init_base_troops - (init_mult_troops * players.Count), MINIMUM_PLACEMENT_TROOPS);
		init_placement_count = 0;
		game_state = State.INITIAL_PLACEMENT;
		OnInitialPlacement?.Invoke();
		LoadTurn();
	}

	private void InitialPlacementTerritory(Territory territory) {
		territory.AddTroops(1);
		init_placement_count++;
		OnTerritoryCountChanged?.Invoke(territory, TerritoryChangeType.PLACEMENT);
		OnLog?.Invoke($"{territory.Owner.name} placed at {territory.name}.");
	}

	private bool AllInitiallyPlaced() => init_placement_count >= init_placement_max;

	// ----- // PRIMARY // ----- //

	void StartPrimary() {
		total_turn = 0;
		sub_turn = SubTurn.PLACE;
		game_state = State.PRIMARY;
		OnPrimary?.Invoke();
		LoadTurn();
	}

	public void CashInTroops(Territory territory, int amount) {
		CashInTroops(current_player, territory, amount);
	}

	public void CashInTroops(Player player, Territory territory, int amount) {

		if (player != current_player) return;
		if (sub_turn != SubTurn.PLACE) return;
		if (!player.CanAfford(amount) || territory.Owner != player) return;

		territory.AddTroops(amount);
		player.SubCurrency(amount);
		OnTerritoryCountChanged?.Invoke(territory, TerritoryChangeType.PLACEMENT);
		OnLog?.Invoke($"{player.name} cashed in {amount} troops at {territory.name}.");

		if (!player.SpareChange())
			IterateSubTurn();
	}

	private void AttackTerritory(Territory from_terri, Territory to_terri) {
		if (from_terri.Owner != current_player || to_terri.Owner == current_player) return;
		if (from_terri.troop_count <= MIN_TROOPS) return;
		if (!from_terri.IsAdjacentTo(to_terri)) return;

		AttackRound(from_terri, to_terri);

		OnTerritoryCountChanged?.Invoke(from_terri, TerritoryChangeType.CONQUEST);
		OnTerritoryCountChanged?.Invoke(to_terri, TerritoryChangeType.CONQUEST);
	}

	private void AttackRound(Territory from_terri, Territory to_terri) {
	
		int attack_losses = 0;
		int defense_losses = 0;
		
		int[] attacking = GetRolls(from_terri, true);
		int[] defending = GetRolls(to_terri, false);
		if (IsRollEmpty(attacking, defending, 0)) return;		
		
		if (attacking[0] > defending[0]) defense_losses++; else attack_losses++;
		if (!IsRollEmpty(attacking, defending, 1)) {
			if (attacking[1] > defending[1]) defense_losses++; else attack_losses++;
		}
		if (!IsRollEmpty(attacking, defending, 2)) {
			if (attacking[2] > defending[2]) defense_losses++; else attack_losses++;
		}
		
		from_terri.RemoveTroops(attack_losses);
		to_terri.RemoveTroops(defense_losses);
	}

    static AttackResult CheckAttackState(Territory from_terri, Territory to_terri) {
		if (from_terri.troop_count < 2) return AttackResult.FAILED;
		if (to_terri.troop_count < 1) return AttackResult.CONQUEST;
		return AttackResult.STANDARD;
	}

	// ----- // TURNS // ----- //

	private void LoadTurn() {
		if (players.Count == 0)
			return;
		IterateTurn();
		switch (game_state) {
			case State.CLAIMANTS: ClaimantsTurn(); break;
			case State.INITIAL_PLACEMENT: InitialPlacementTurn(); break;
			case State.PRIMARY: PrimaryTurn(); break;
		}
		OnUIUpdate?.Invoke();
	}

	private void IterateTurn() {

		current_player_turn++;
		total_turn++;

		if (current_player_turn >= players.Count) current_player_turn = 0;

		if (total_turn <= players.Count) sub_turn = SubTurn.ATTACK;
		else sub_turn = SubTurn.PLACE;
		
		OnUIUpdate?.Invoke();
	}

	private void IterateSubTurn() {
		if (game_state != State.PRIMARY)
			return;

		switch (sub_turn) {
			case SubTurn.PLACE: sub_turn = SubTurn.ATTACK; break;
			case SubTurn.ATTACK: sub_turn = SubTurn.FORTIFY; break;
			case SubTurn.FORTIFY: EndFortify(); break;
		}

		OnUIUpdate?.Invoke();
	}

	private void EndFortify() {
		if (GameComplete()) return;
		LoadTurn();
	}

	private bool GameComplete() {
		Player winner = territories.Values.FirstOrDefault()?.Owner;
		if (winner != null && territories.Values.All(territory => territory.Owner == winner)) {
			game_state = State.ENDGAME;
			sub_turn = SubTurn.NULL;
			OnLog?.Invoke($"{winner.name} has won the game.");
			return true;
		}
		return false;
	}

	private void ClaimantsTurn() {
		OnClaimantsTurn?.Invoke();
		if (AllClaimed()) {
			StartInitialPlacement();
			return;
		}
		OnLog?.Invoke($"{current_player.name}'s turn to claim.");
		current_player.RequestClaim();
	}

	private void InitialPlacementTurn() {
		OnInitialPlacementTurn?.Invoke();
		if (AllInitiallyPlaced()) {
			StartPrimary();
			return;
		}
		OnLog?.Invoke("ATTEMPTING TURN!!!!!");
		current_player.RequestPlacement();
	}

	private void PrimaryTurn() {
		OnPrimaryTurn?.Invoke();
		current_player.AddCurrency(CalculatePlayerProfit(current_player));
		current_player.RequestPlay();
	}

	// ----- // SPOKEN FROM PLAYERS // ----- //

	public bool SpeakSkip() {
		return SpeakSkip(current_player);
	}

	public bool SpeakSkip(Player player) {
		if (game_state == State.ENDGAME)
			return ErrorWrapper("SpeakSkip Fail: The game has ended.");
		if (player != current_player) 
			return ErrorWrapper("SpeakSkip Fail: Attempted skip from non-current player");
		pending_conquest_from = null;
		pending_conquest_to = null;
		OnLog?.Invoke($"{player.name} skipped their turn.");
		IterateSubTurn();
		return true;
	}

	// Claims //

	public bool SpeakClaim(Territory territory) {
		if (!local_turn)
			return ErrorWrapper("SpeakClaim Fail: Attempted to claim locally from external source");
		return SpeakClaim(current_player, territory);
	}

	public bool SpeakClaim(Player player, Territory territory) {
		if (game_state != State.CLAIMANTS)
			return ErrorWrapper($"SpeakClaim Fail: Game is not in the Claimants State. [{player.name}]");
		if(territory == null)
			return ErrorWrapper($"SpeakClaim Fail: Territory is null. [{player.name}]");
		if (player != players[current_player_turn])
			return ErrorWrapper($"SpeakClaim Fail: It is not our turn. [{player.name}]");
		if (territory.Owner != null)
			return ErrorWrapper($"SpeakClaim Fail: Territory is owned. [{player.name}], Territory: [{territory.name}], [{territory.Owner.name}]");
		ClaimTerritory(player, territory);
		LoadTurn();
		return true;
	}

	// Initial Placements //

	public bool SpeakInitialPlacement(Territory territory) {
		if (!local_turn)
			return ErrorWrapper("SpeakInitialPlacement Fail: Not local player's turn.");
		return SpeakInitialPlacement(current_player, territory);
	}

	public bool SpeakInitialPlacement(Player player, Territory territory) {
		if (game_state != State.INITIAL_PLACEMENT)
			return ErrorWrapper($"SpeakInitialPlacement Fail: Game is not in Initial Placments state. [{player.name}]");
		if (AllInitiallyPlaced())
			return ErrorWrapper($"SpeakInitialPlacement Fail: All initial placements completed. [{player.name}]");
		if (territory == null)
			return ErrorWrapper($"SpeakInitialPlacement Fail: The territory is null. [{player.name}]");
		if (player != players[current_player_turn])
			return ErrorWrapper($"SpeakInitialPlacement Fail: It is not our turn. [{player.name}]");
		if (territory.Owner != player)
			return ErrorWrapper($"SpeakInitialPlacement Fail: Territory is not owned by us. [{player.name}]");
		InitialPlacementTerritory(territory);
		LoadTurn();
		return true;
	}

	// Placements //

	public bool SpeakPlacement(Territory territory, int amount) {
		if (!local_turn)
			return ErrorWrapper("SpeakPlacement Fail: Not local player's turn.");
		return SpeakPlacement(current_player, territory, amount);
	}

	public bool SpeakPlacement(Player player, Territory territory, int amount) {
		if (game_state != State.PRIMARY)
			return ErrorWrapper($"SpeakPlacement Fail: Game is not in Primary state. [{player.name}]");
		if(territory == null)
			return ErrorWrapper($"SpeakPlacement Fail: The territory is null. [{player.name}]");
		if (player != players[current_player_turn])
			return ErrorWrapper($"SpeakPlacement Fail: It is not our turn. [{player.name}]");
		if (territory.Owner != player)
			return ErrorWrapper($"SpeakPlacement Fail: Territory is not owned by us. [{player.name}]");
		if (amount < 1 || amount > player.currency)
			return ErrorWrapper($"SpeakPlacement Fail: Invalid amount. [{amount}/{player.currency}]");
		CashInTroops(player, territory, amount);
		return true;
	}

	// Fortify //

	public bool SpeakFortification(Territory from_territory, Territory to_territory, int amount) {
		if (game_state != State.PRIMARY)
			return ErrorWrapper($"SpeakFortification Fail: Game is not in Primary state.");
		if (sub_turn != SubTurn.FORTIFY)
			return ErrorWrapper($"SpeakFortification Fail: Fortification is only available after attacking.");
		if (from_territory == null || to_territory == null)
			return ErrorWrapper($"SpeakFortification Fail: A territory is null.");
		if (from_territory == to_territory)
			return ErrorWrapper($"SpeakFortification Fail: Territories must be different.");
		if (amount < 1)
			return ErrorWrapper($"SpeakFortification Fail: Amount is less than one.");
		if (from_territory.troop_count - amount < MIN_TROOPS)
			return ErrorWrapper($"SpeakFortification Fail: from_territory cannot sustain the loss.");
		if (from_territory.Owner != current_player || to_territory.Owner != current_player)
			return ErrorWrapper($"SpeakFortification Fail: Territories are not owned by the current player.");
		if (!CalculateRoutesFromTerritory(from_territory).ContainsKey(to_territory))
			return ErrorWrapper($"SpeakFortification Fail: Territories are not connected.");
		
		TransferTroops(from_territory, to_territory, amount);
		IterateSubTurn();

		return true;
	}

	public bool SpeakConquestDivision(Territory from_territory, Territory to_territory, int amount) {
		if (game_state != State.PRIMARY || sub_turn != SubTurn.ATTACK)
			return ErrorWrapper("SpeakConquestDivision Fail: Troop division is only available after a conquest during attacking.");
		if (from_territory == null || to_territory == null)
			return ErrorWrapper("SpeakConquestDivision Fail: A territory is null.");
		if (from_territory != pending_conquest_from || to_territory != pending_conquest_to)
			return ErrorWrapper("SpeakConquestDivision Fail: Territories do not match the pending conquest.");
		if (amount < 0)
			return ErrorWrapper("SpeakConquestDivision Fail: Amount is less than zero.");
		if (from_territory.troop_count - amount < MIN_TROOPS)
			return ErrorWrapper("SpeakConquestDivision Fail: Attacking territory cannot sustain the loss.");
		if (from_territory.Owner != current_player || to_territory.Owner != current_player)
			return ErrorWrapper("SpeakConquestDivision Fail: Territories are not owned by the current player.");
		if (!from_territory.IsAdjacentTo(to_territory))
			return ErrorWrapper("SpeakConquestDivision Fail: Territories are not adjacent.");

		if (amount > 0)
			TransferTroops(from_territory, to_territory, amount);
		pending_conquest_from = null;
		pending_conquest_to = null;
		return true;
	}

	private void TransferTroops(Territory from_territory, Territory to_territory, int amount) {
		from_territory.RemoveTroops(amount);
		to_territory.AddTroops(amount);
		OnTerritoryCountChanged?.Invoke(from_territory, TerritoryChangeType.PLACEMENT);
		OnTerritoryCountChanged?.Invoke(to_territory, TerritoryChangeType.PLACEMENT);
	}

	// Conquest //

	public bool SpeakBlitz(Territory from_territory, Territory to_territory) => SpeakBlitz(current_player, from_territory, to_territory);
	public bool SpeakBlitz(Player player, Territory from_territory, Territory to_territory) {
		if(!ConquestChecks(player, from_territory, to_territory)) return false;
		do AttackTerritory(from_territory, to_territory);
		while (CheckAttackState(from_territory, to_territory) == AttackResult.STANDARD);
		EndConquest(from_territory, to_territory);
		return true;
	}

	public bool SpeakSingle(Territory from_territory, Territory to_territory) => SpeakSingle(current_player, from_territory, to_territory);
	public bool SpeakSingle(Player player, Territory from_territory, Territory to_territory) {
		if(!ConquestChecks(player, from_territory, to_territory)) return false;
		AttackTerritory(from_territory, to_territory);
		EndConquest(from_territory, to_territory);
		return true;
	}	

	void EndConquest(Territory from_territory, Territory to_territory) {

		if (CheckAttackState(from_territory, to_territory) != AttackResult.CONQUEST) return;

		from_territory.RemoveTroops(MIN_TROOPS);
		to_territory.SetTroops(MIN_TROOPS);
		SetTerritoryOwnership(from_territory.Owner, to_territory);
		OnTerritoryCountChanged?.Invoke(to_territory, TerritoryChangeType.CONQUEST);
		OnTerritoryCountChanged?.Invoke(from_territory, TerritoryChangeType.CONQUEST);
	
		if (from_territory.troop_count > MIN_TROOPS) {
			pending_conquest_from = from_territory;
			pending_conquest_to = to_territory;
		}

		// Bots divide inside RequestConquestDivision; the local player divides through the UI.
		current_player.RequestConquestDivision(from_territory, to_territory);
		if (local_turn && pending_conquest_from != null)
			OnLocalConquestDivison?.Invoke(from_territory, to_territory);
	}

	public bool ConquestChecks(Player player, Territory from_territory, Territory to_territory) {
		if (game_state != State.PRIMARY)
			return ErrorWrapper($"SpeakSingle Fail: Game is not in Primary state. [{player.name}]");
		if(from_territory == null)
			return ErrorWrapper($"SpeakSingle Fail: The attacking territory is null. [{player.name}]");
		if(to_territory == null)
			return ErrorWrapper($"SpeakSingle Fail: The defending territory is null. [{player.name}]");
		if (player != current_player)
			return ErrorWrapper($"SpeakSingle Fail: It is not our turn. [{player.name}]");
		if (sub_turn != SubTurn.ATTACK)
			return ErrorWrapper($"SpeakSingle Fail: Attacks are only available during the attack subturn. [{player.name}]");
		if (pending_conquest_from != null)
			return ErrorWrapper($"SpeakSingle Fail: Resolve or skip the pending conquest division first. [{player.name}]");
		if (from_territory.Owner != player)
			return ErrorWrapper($"SpeakSingle Fail: Attacking territory is not owned by us. [{player.name}]");
		if (to_territory.Owner == player)
			return ErrorWrapper($"SpeakSingle Fail: Defending territory is owned by us. [{player.name}]");
		if (from_territory.troop_count < 2)
			return ErrorWrapper($"SpeakSingle Fail: Attacking territory does not have enough troops. [{player.name}]");
		if (to_territory.troop_count < 1)
			return ErrorWrapper($"SpeakSingle Fail: Defending territory has no troops. [{player.name}]");
		if (!from_territory.neighbours.Contains(to_territory))
			return ErrorWrapper($"SpeakSingle Fail: Territories are not neighbours. [{player.name}]");
		return true;
	}	

	// ----- // GENERIC METHODS // ----- //

	public static List<T> Shuffle<T>(List<T> list) {
		for (int i = list.Count - 1; i > 0; i--) {
			int j = random.Next(i + 1);
			(list[i], list[j]) = (list[j], list[i]);
		}
		return list;
	}

	public bool ErrorWrapper(string message) {
		OnLog?.Invoke(message);
		return false;
	}

	// ----- // GETTERS AND SETTERS // ----- //

	// --- // Get Methods // --- //

	public Dictionary<Territory, List<Territory>> CalculateRoutesFromTerritory(Territory starting_territory) {

		Dictionary<Territory, List<Territory>> routes = [];

		if (starting_territory == null)
			return null;

		routes[starting_territory] = [starting_territory];
		Queue<Territory> search_queue = new();
		search_queue.Enqueue(starting_territory);

		while (search_queue.Count > 0) {
			Territory current = search_queue.Dequeue();
			foreach (Territory neighbour in current.neighbours) {
				if (neighbour.Owner == current_player && !routes.ContainsKey(neighbour)) {
					routes[neighbour] = [.. routes[current], neighbour];
					search_queue.Enqueue(neighbour);
				}
			}
		}

		return routes;
	}

	public List<Territory> GetRouteBetweenTerritories(Territory start, Territory end) {
		if (!CalculateRoutesFromTerritory(start).TryGetValue(end, out var route))
			return null;
		return route;
	}

	private int CalculatePlayerProfit(Player player) {

		ErrorWrapper($"Territories per troop: {territories_per_troop}");
		ErrorWrapper($"Player territory count: {GetPlayerTerritories(player).Count}");

		int result = Math.Max(GetPlayerTerritories(player).Count / territories_per_troop, 3);

		foreach (Region region in regions.Values) {
			if (region.complete) {
				if (region.owner == player) {
					result += region.bonus;
				}
			}
		}
		
		return result;
	}

	public Territory GetTerritoryByColour(string colour) {
		if (colour == "#000000")
			return null;
		territories.TryGetValue(colour, out var territory);
		return territory;
	}

	public Territory GetTerritoryByID(string id) {
		territories_id.TryGetValue(id, out var territory);
		return territory;
	}

	public Region GetRegion(string id) {
		regions.TryGetValue(id, out var region);
		return region;
	}

	public int GetRemainingPlacementsPerPlayer(){ // Not a true metric, just used by UI
		return (init_placement_max / players.Count) - ((total_turn - 1) / players.Count);
	}

	// --- // Territory List Processing // --- //

	public IReadOnlyCollection<Territory> GetPlayerTerritories(Player player) {
		return player_territories.TryGetValue(player, out var set) ? set : Array.Empty<Territory>();
	}

	public Dictionary<Player, int> GetPlayerTerritoryCounts() {
		var counts = new Dictionary<Player, int>();
		foreach (var entry in player_territories)
			counts[entry.Key] = entry.Value.Count;
		return counts;
	}

	public IReadOnlyCollection<Territory> GetMissingRegionPieces(Player player) {
		
		var result =  new HashSet<Territory>();
		var owned = player_territories[player];

		foreach (Region region in regions.Values) {
			Territory missing = null;
			foreach (Territory territory in region.Territories) {
				if (!owned.Contains(territory)) {
					if (missing != null) { 
						missing = null; 
						break; 
					}
					missing = territory;
				}
			}
			if (missing != null)
				result.Add(missing);
		}

		return result;
	}

	public IReadOnlyCollection<Territory> GetOtherMissingRegionPieces(Player player) {

		var result =  new HashSet<Territory>();
		foreach (Player other_player in players) {
			if (other_player != player && other_player != null){
				foreach (Territory territory in GetMissingRegionPieces(other_player)) 
					result.Add(territory);
			}
		}

		return result;
	}

	public IReadOnlyCollection<Territory> GetFreeTerritories() => free_territories;
}
