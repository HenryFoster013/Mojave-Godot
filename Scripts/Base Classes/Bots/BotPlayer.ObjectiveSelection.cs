namespace Mojave;
using ObjectiveType = BotObjective.ObjectiveType;

public partial class BotPlayer : Player {

	// ---------- // ---------- // Objective Selection // ---------- // ---------- //

	private List<BotObjective> current_objectives = [];

	private void SelectObjectives(int troop_budget) {
		current_objectives = CollectObjectives([
			.. CollectOpp_CompleteRegion(troop_budget),
			.. CollectOpp_WipePlayer(troop_budget),
			.. CollectOpp_SettleRegion(),
			.. CollectOpp_ShatterRegion(troop_budget),
			.. CollectOpp_WeakenOpponent(troop_budget),
			.. CollectOpp_Chaos(troop_budget),
			.. CollectOpp_LittleThorn(troop_budget),
			.. CollectOpp_BalanceOut(troop_budget),
			.. CollectOpp_OpposingForce(troop_budget),
		], troop_budget);
	}

	/*
		Greedily collects the best objectives based on value and the cost to the budget.
		Candidates are ranked by value per troop, with OBJ_COST_SOFTENING added to the cost so large pushes are not
		crowded out by cheap objectives.
		Any collisions are ignored (the first found / highest value to cost is favoured).
		An absorber territory recieves the remaining budget.
	*/

	private List<BotObjective> CollectObjectives(IEnumerable<BotObjective> candidates, int troop_budget) {

		List<BotObjective> chosen = [];
		int remaining = troop_budget;

		foreach (BotObjective objective in candidates
			.Where(o => o.value > 0)
			.OrderByDescending(o => o.value / (o.total_recruit_cost + OBJ_COST_SOFTENING))) {
			
			if (objective.total_recruit_cost > remaining || chosen.Any(objective.CollidesWith))
				continue;
			
			chosen.Add(objective);
			remaining -= objective.total_recruit_cost;
		}

		BotObjective absorber = chosen
			.Where(o => o.AcceptsAdditionalRecruits())
			.OrderByDescending(o => o.value)
			.FirstOrDefault();

		if (absorber != null)
			absorber.additional_gifted_recruits = remaining;

		return chosen;
	}

	// ---------- // ---------- // Objective Collection (Multiple Objective Objects) // ---------- // ---------- //

	/*
		Looks to complete a region.
	*/
	private IEnumerable<BotObjective> CollectOpp_CompleteRegion(int troop_budget) {
		foreach (Region region in manager.Regions.Values) {
			
			List<Territory> missing = region.Territories.Where(t => t.Owner != this).ToList();
			
			if (missing.Count == 0 || missing.Count == region.Territories.Count || missing.Count > OBJ_REGION_MAX_MISSING)
				continue;

			ObjectiveType type = missing.Count == 1 ? ObjectiveType.CompleteRegion : ObjectiveType.ConquerRegion;
			BotObjective plan = PlanAllOrNothing(type, missing, troop_budget);
			if (plan != null) yield return plan;
		}
	}

	/*
		Looks to annihilate players.
	*/
	private IEnumerable<BotObjective> CollectOpp_WipePlayer(int troop_budget) {
		foreach (IGrouping<Player, Territory> opponent in EnemyGroups()) {
			
			if (opponent.Count() > OBJ_WIPE_MAX_TERRITORIES)
				continue;

			BotObjective plan = PlanAllOrNothing(ObjectiveType.ConquerPlayer, opponent, troop_budget);
			if (plan != null) yield return plan;
		}
	}

	/*
		Reinforce exposed regions / shares of regions
	*/
	private IEnumerable<BotObjective> CollectOpp_SettleRegion() {
		foreach (Region region in manager.Regions.Values) {

			float ownership = RegionFractionalOwnership(region);
			if (ownership == 0f) continue;

			Dictionary<Territory, int> placements = [];
			foreach (Territory territory in region.Territories) {
				if (territory.Owner == this && territory.troop_count < OBJ_SETTLE_GARRISON && territory.neighbours.Any(IsEnemy))
					placements[territory] = OBJ_SETTLE_GARRISON - territory.troop_count;
			}

			if (placements.Count > 0)
				yield return PlanPlacement(ObjectiveType.Settle, OBJ_SETTLE_VALUE * region.bonus * ownership, placements);
		}
	}

	/*
		Break a region by pocketing a territory then going on a rampage through the area
	*/
	private IEnumerable<BotObjective> CollectOpp_ShatterRegion(int troop_budget) {
		
		(ObjectiveType type, int garrison)[] variants = [(ObjectiveType.BreakRegion, 0), (ObjectiveType.PocketRegion, OBJ_POCKET_GARRISON)];

		foreach (Region region in manager.Regions.Values.Where(IsHeldByOpponent)) {
			foreach (var (type, garrison) in variants) {
				BotObjective best = region.Territories
					.Select(t => PlanAllOrNothing(type, [t], troop_budget, garrison))
					.Where(plan => plan != null)
					.MaxBy(plan => plan.value);
				if (best != null) yield return best;
			}
		}
	}

	/*
		Pushes through easy to take territories, biasing owned regions, to try to weaken a child.
		Capped by OBJ_WEAKEN_MAX_STEPS.
	*/
	private IEnumerable<BotObjective> CollectOpp_WeakenOpponent(int troop_budget) {
		foreach (IGrouping<Player, Territory> opponent in EnemyGroups()) {
			
			List<Territory> ordered = opponent
				.OrderByDescending(t => IsHeldByOpponent(t.region))
				.ThenBy(t => t.troop_count)
				.ToList();

			if (PlanWeakenChain(ordered, troop_budget, null) is BotObjective main)
				yield return main;

			IEnumerable<Territory> seeds = ordered
				.Where(t => t.neighbours.Any(n => n.Owner == this))
				.OrderBy(t => t.troop_count)
				.Take(OBJ_WEAKEN_MAX_SEEDS);

			foreach (Territory seed in seeds) {
				if (PlanWeakenChain(ordered, troop_budget, seed) is BotObjective plan)
					yield return plan;
			}
		}
	}

	/*
		Sweep several regions and stormroll across the map to invoke chaos and break the state of play.
	*/
	private IEnumerable<BotObjective> CollectOpp_Chaos(int troop_budget) {
		
		List<Territory> enemy_land = EnemyTerritories()
			.OrderByDescending(t => t.region.bonus)
			.ThenBy(t => t.troop_count)
			.ToList();

		foreach (Territory seed in enemy_land) {
			AttackChain chain = new(this, ObjectiveType.InvokeChaos, troop_budget, 0);
			if (chain.TryStep(seed) == null)
				continue;

			HashSet<Region> visited = [seed.region];
			while (visited.Count < OBJ_CHAOS_MAX_STEPS && chain.Extend(enemy_land.Where(t => !visited.Contains(t.region))) is Territory next)
				visited.Add(next.region);

			if (visited.Count >= 2 && chain.Build() is BotObjective plan)
				yield return plan;
		}
	}

	/*
		If we hold one or two territories in a region owned by a single opponent, reinforce it to prevent region completion
	*/
	private IEnumerable<BotObjective> CollectOpp_LittleThorn(int troop_budget) {
		foreach (Region region in manager.Regions.Values) {

			List<Territory> ours = region.Territories.Where(t => t.Owner == this).ToList();
			List<Territory> theirs = region.Territories.Where(IsEnemy).ToList();
			if (ours.Count is 0 or > 2 || theirs.Count == 0 || theirs.Select(t => t.Owner).Distinct().Count() != 1)
				continue;

			Dictionary<Territory, int> placements = [];
			float chance_before = 1f;
			float chance_after = 1f;
			foreach (Territory piece in ours) {
				int attackers = piece.neighbours.Where(IsEnemy).Select(n => n.troop_count).DefaultIfEmpty(0).Max();
				int garrison = piece.troop_count;
				while (garrison - piece.troop_count < troop_budget && Odds(attackers, garrison).Chance > OBJ_SAFE_DEFENSE_CHANCE)
					garrison++;

				chance_before *= Odds(attackers, piece.troop_count).Chance;
				chance_after *= Odds(attackers, garrison).Chance;
				if (garrison > piece.troop_count)
					placements[piece] = garrison - piece.troop_count;
			}

			if (placements.Count > 0)
				yield return PlanPlacement(ObjectiveType.PreventRegion, region.bonus * OBJ_DENIAL_VALUE * (chance_before - chance_after), placements);
		}
	}

	/*
		Place troops on territories threatened by a large enemy gradient.
	*/
	private IEnumerable<BotObjective> CollectOpp_BalanceOut(int troop_budget) {
		Territory staging = OwnedTerritories()
			.Where(t => t.troop_count < OBJ_RESERVE_GARRISON && t.neighbours.Any(IsEnemy))
			.OrderByDescending(EnemyNeighbours)
			.ThenBy(t => t.troop_count)
			.FirstOrDefault();

		int count = staging == null ? 0 : Math.Min(OBJ_RESERVE_GARRISON - staging.troop_count, troop_budget);
		if (count > 0)
			yield return PlanPlacement(ObjectiveType.BuildReserve, count * OBJ_RESERVE_VALUE, new() { [staging] = count });
	}

	/*
		Prepares future attacks by placing troops on edge territories to build an opposing force for use in a future turn.
	*/
	private IEnumerable<BotObjective> CollectOpp_OpposingForce(int troop_budget) {
		foreach (Territory target in EnemyFrontier()) {
			AttackChain chain = new(this, ObjectiveType.BuildOpposingForce, troop_budget, 0);
			if (chain.TryStep(target) is int funding && funding > 0 && chain.Build(staging: true) is BotObjective plan)
				yield return plan;
		}
	}

	// ---------- // ---------- // Objective Planning (Single Objective Objects) // ---------- // ---------- //

	/*
		Generates a chain of objectives for the weaken opportunity.
	*/
	private BotObjective PlanWeakenChain(List<Territory> ordered, int troop_budget, Territory seed) {
		AttackChain chain = new(this, ObjectiveType.WeakenPlayer, troop_budget, 0);
		int steps = 0;

		if (seed != null) {
			if (chain.TryStep(seed) == null)
				return null;
			steps = 1;
		}

		while (steps < OBJ_WEAKEN_MAX_STEPS && chain.Extend(ordered) != null)
			steps++;

		return chain.Build();
	}

	/*
		Plans a rampage of territories, keeping a certain garrison and stopping if bleeding through the budget.
	*/
	private BotObjective PlanAllOrNothing(ObjectiveType type, IEnumerable<Territory> targets, int troop_budget, int garrison = 0) {
		
		AttackChain chain = new(this, type, troop_budget, garrison);
		List<Territory> pending = targets.OrderBy(t => t.troop_count).ToList();
		
		while (pending.Count > 0) {
			Territory next = pending.FirstOrDefault(chain.CanReach);
			if (next == null || chain.TryStep(next) == null)
				return null;
			pending.Remove(next);
		}

		return chain.Build();
	}

	/*
		Generic troop placements
	*/
	private static BotObjective PlanPlacement(ObjectiveType type, float value, Dictionary<Territory, int> placements) {
		BotObjective objective = new(type, value);
		foreach (var (territory, count) in placements)
			objective.desired_placements[territory] = count;
		return objective;
	}

	// ---------- // ---------- // Attack Chain // --------- // --------- //
	
	/*
		Plans attacks against the board as it stands. Each attack is resolved in expectation: the attacker keeps one troop
		and pushes its survivors into the territory it conquers, so a later step can attack from there.
		Survivors are projected conditional on the attack succeeding, so a conquered territory is not under-garrisoned.
		Each step is weighted by the chance the chain has survived to reach it.
	*/

	private sealed class AttackChain {

		private readonly BotPlayer bot;
		private readonly ObjectiveType objective_type;

		private readonly int budget;
		private readonly int garrison;
		
		private readonly Dictionary<Territory, int> troops = [];   // Projected troops on territories we will own
		private readonly HashSet<Territory> fundable = [];         // Territories we hold now and have not attacked from yet
		private readonly Dictionary<Player, int> pieces_left = []; // Territories each opponent still holds in the projection
		private readonly HashSet<Region> opponent_held;            // Regions one opponent holds entirely at the snapshot

		private readonly HashSet<Region> broken = [];
		private readonly Dictionary<Territory, int> placements = [];
		private readonly List<(Territory source, Territory target)> steps = [];

		private float value;
		private float attempt = 1f;                                // Chance the chain is still intact at the next step

		/*
			Snapshots the board for planning: our territories with their troops, how many territories each opponent holds, and the regions one opponent holds entirely.
		*/
		public AttackChain(BotPlayer bot, ObjectiveType objective_type, int budget, int garrison) {
			this.bot = bot;
			this.objective_type = objective_type;
			this.budget = budget;
			this.garrison = garrison;

			foreach (Territory territory in bot.OwnedTerritories()) {
				troops[territory] = territory.troop_count;
				fundable.Add(territory);
			}
			foreach (Territory territory in bot.EnemyTerritories())
				pieces_left[territory.Owner] = pieces_left.GetValueOrDefault(territory.Owner) + 1;
			opponent_held = new(bot.manager.Regions.Values.Where(bot.IsHeldByOpponent));
		}

		private int Cost => placements.Values.Sum();

		// Projects if an enemy territory will be reachable.
		public bool CanReach(Territory target) => bot.IsEnemy(target) && !troops.ContainsKey(target) && BestSource(target) != null;

		// Returns the neighbour of a target that we hold or will hold, with the most troops; null if there is none.
		private Territory BestSource(Territory target) => target.neighbours.Where(troops.ContainsKey).MaxBy(n => troops[n]);

		// Commits the first candidate, in order, that TryStep accepts, and returns it. Returns null if none can be attacked.
		public Territory Extend(IEnumerable<Territory> candidates) {
			foreach (Territory candidate in candidates) {
				if (TryStep(candidate) != null)
					return candidate;
			}
			return null;
		}

		/*
			Commits an attack on the target. Tries each neighbour we hold or will hold as the source, strongest first, 
			(greedy, first that works is taken) adds troops when necessary. Checks chances and updates potential garrison.
		*/
		public int? TryStep(Territory target) {
			if (!CanReach(target))
				return null;

			foreach (Territory source in target.neighbours.Where(troops.ContainsKey).OrderByDescending(n => troops[n])) {
				int limit = fundable.Contains(source) ? Math.Min(OBJ_MAX_FUNDING_PER_STEP, budget - Cost) : 0;
				for (int extra = 0; extra <= limit; extra++) {
					int attackers = troops[source] + extra;
					Outcome odds = Odds(attackers, target.troop_count);
					float survivors = attackers - odds.LossesIfWon;
					if (odds.Chance < OBJ_MIN_CONQUEST_CHANCE || survivors - MIN_TROOPS < garrison)
						continue;

					Commit(source, target, extra, odds, survivors);
					return extra;
				}
			}
			return null;
		}

		/*
			Records an attack step.
		*/
		private void Commit(Territory source, Territory target, int extra, Outcome odds, float survivors) {
			if (extra > 0) {
				placements[source] = placements.GetValueOrDefault(source) + extra;
				troops[source] += extra;
			}

			value += attempt * (OBJ_ENEMY_TROOP_VALUE * odds.DefenderLosses - OBJ_LOSS_COST * odds.AttackerLosses);
			float conquest = attempt * odds.Chance;
			value += conquest * Conquer(source, target, survivors);
			attempt = conquest;
			steps.Add((source, target));
			fundable.Remove(source);
		}

		/*
			Projects the potential conquest of a territory
		*/
		private float Conquer(Territory source, Territory target, float survivors) {
			Region region = target.region;
			Player previous_owner = target.Owner;

			troops[source] = MIN_TROOPS;
			troops[target] = Math.Max(MIN_TROOPS, (int)MathF.Round(survivors) - MIN_TROOPS);

			float gain = OBJ_TERRITORY_VALUE;
			if (garrison > 0)
				gain += OBJ_FOOTHOLD_VALUE;
			if (opponent_held.Contains(region) && broken.Add(region))
				gain += region.bonus * OBJ_DENIAL_VALUE;
			if (region.Territories.All(troops.ContainsKey))
				gain += region.bonus * OBJ_BONUS_VALUE;
			if (--pieces_left[previous_owner] == 0)
				gain += OBJ_ELIMINATION_VALUE;
			return gain;
		}

		/*
			Converts the collected chain into an objective
		*/
		public BotObjective Build(bool staging = false) {

			if (steps.Count == 0)
				return null;

			BotObjective objective = new(objective_type, staging ? value * OBJ_FUTURE_DISCOUNT : value);
			foreach (var (territory, count) in placements)
				objective.desired_placements[territory] = count;
			
			if (!staging) {
				objective.desired_attack_order.AddRange(steps);
				objective.reserves_expended.AddRange(steps.Select(step => step.source).Distinct());
			}

			return objective;
		}
	}
}