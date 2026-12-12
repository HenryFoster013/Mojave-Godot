namespace Mojave;

/*
	This is the main part of the class and handles the primary game loop.
	This does not manage claimancy, the initial placemenets and selection / objective logic.
*/

public partial class BotPlayer : Player {

	Random random = new Random();

	// ---------- // ---------- // GENERIC // ----------// ---------- //

	// ----- // Initialisation // ----- //

	public BotPlayer(GameManager _manager, string _name, string _colour) : base(_manager, _name, _colour) {
		type = PlayerType.BOT;
		manager.OnInitialPlacement += InitialPlacementStarted;
	}

	// ----- // Generic // ----- //

	private static Task Pause(float duration) => Task.Delay(TimeSpan.FromSeconds(duration));

	public override async void RequestPlay() {
		
		await Pause(DELAY_TURN_START);

		SelectObjectives(currency);
		await RunPlacements();
		await RunAttacks();
		await RunFortification();
	}

	// ---------- // ---------- // PLACEMENTS // ----------// ---------- //

	private async Task RunPlacements() {

		if (manager.sub_turn != SubTurn.PLACE) return;

		foreach (var (territory, count) in CollectPlannedPlacements()) {
			await Pause(DELAY_PLACEMENT);
			manager.SpeakPlacement(this, territory, count);
		}

		await EndPhase(SubTurn.PLACE);
	}

	private IEnumerable<(Territory territory, int count)> CollectPlannedPlacements() {
		foreach (BotObjective objective in current_objectives) {
			foreach (var placement in objective.desired_placements)
				yield return (placement.Key, placement.Value);
			if (objective.additional_gifted_recruits > 0)
				yield return (objective.additional_placement_target, objective.additional_gifted_recruits);
		}
	}

	// ---------- // ---------- // ATTACKING // ----------// ---------- //

	private List<(Territory source, Territory target)> remaining_steps = [];

	private async Task RunAttacks() {

		foreach (BotObjective objective in current_objectives) {
			for (int i = 0; i < objective.desired_attack_order.Count; i++) {

				var (source, target) = objective.desired_attack_order[i];
				bool staged = manager.current_player == this && WiseAttack(source, target);
				if (staged)
					manager.StageBotAction(source, target);
				await Pause(DELAY_ATTACK);

				if (staged && manager.current_player == this && manager.sub_turn == SubTurn.ATTACK)
					manager.ClearBotAction();
				if (!staged || manager.current_player != this || !WiseAttack(source, target))
					break;

				remaining_steps = objective.desired_attack_order.Skip(i + 1).ToList();
				manager.SpeakBlitz(this, source, target);
			}
		}

		remaining_steps = [];
		await EndPhase(SubTurn.ATTACK);
	}

	// ----- // Attack Checks // ----- //

	private bool LegalAttack(Territory source, Territory target) =>
		source.Owner == this
		&& manager.sub_turn == SubTurn.ATTACK
		&& IsEnemy(target)
		&& source.IsAdjacentTo(target);

	private bool WiseAttack(Territory source, Territory target) => 
		LegalAttack(source, target)
		&& Odds(source.troop_count, target.troop_count).Chance >= OBJ_MIN_CONQUEST_CHANCE;

	// ----- // Post Conquest Division // ----- //

	public override void RequestConquestDivision(Territory from_territory, Territory to_territory) {
		
		int available = from_territory.troop_count - MIN_TROOPS;
		if (available < 1) return;

		bool chain_continues = remaining_steps.Any(step => step.source == to_territory);
		int to_move = chain_continues ? available : DefensiveConquestDivide(from_territory, to_territory, available);
		manager.SpeakConquestDivision(from_territory, to_territory, to_move);
	}

	private int DefensiveConquestDivide(Territory from_territory, Territory to_territory, int available) {

		/*
			Calculates how to divide troops based on how exposed two territories are.
		*/

		int from_exposure = EnemyNeighbours(from_territory);
		int to_exposure = EnemyNeighbours(to_territory);

		if (to_exposure > 0 && from_exposure == 0)
			return available;
		if (from_exposure > 0 && to_exposure == 0)
			return MIN_TROOPS;

		float to_share = (to_exposure + 1f) / (from_exposure + to_exposure + 2f);
		return Math.Clamp((int)MathF.Round(available * to_share), MIN_TROOPS, available);
	}

	// ---------- // ---------- // FORTIFICATION // ----------// ---------- //

	private async Task RunFortification() {
		
		if (manager.current_player != this || manager.sub_turn != SubTurn.FORTIFY)
			return;

		var move = FindFortification();
		if (move == null) {
			await EndPhase(SubTurn.FORTIFY);
			return;
		}

		var (source, target) = move.Value;
		manager.StageBotAction(source, target);
		await Pause(DELAY_FORTIFY);

		if (manager.current_player != this || manager.sub_turn != SubTurn.FORTIFY)
			return;

		manager.ClearBotAction();
		int amount = source.troop_count - MIN_TROOPS;
		if (source.Owner == this && target.Owner == this && amount > 0
			&& manager.CalculateRoutesFromTerritory(source).ContainsKey(target)) {
			manager.SpeakFortification(source, target, amount);
			return;
		}
		manager.SpeakSkip(this);
	}

	private (Territory source, Territory target)? FindFortification() {

		List<Territory> owned = OwnedTerritories();
		List<Territory> borders = owned.Where(t => EnemyNeighbours(t) > 0).OrderByDescending(ThreatScore).ToList();

		foreach (Territory source in owned.Where(t => t.troop_count > MIN_TROOPS && EnemyNeighbours(t) == 0).OrderByDescending(t => t.troop_count)) {
			var routes = manager.CalculateRoutesFromTerritory(source);
			Territory target = borders.FirstOrDefault(routes.ContainsKey);
			if (target != null)
				return (source, target);
		}
		return null;
	}

	// ---------- // ---------- // SKIP // ----------// ---------- //

	private async Task EndPhase(SubTurn phase) {
		await Pause(phase == SubTurn.FORTIFY ? DELAY_FORTIFY : DELAY_PHASE_SKIP);
		if (manager.current_player == this && manager.sub_turn == phase)
			manager.SpeakSkip(this);
	}
}
