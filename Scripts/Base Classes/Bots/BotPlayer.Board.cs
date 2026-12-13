namespace Mojave;

public partial class BotPlayer : Player {

    // Generic Lists //

	private List<Territory> OwnedTerritories() => [..manager.GetPlayerTerritories(this)];
	private List<Territory> FreeTerritories() => [..manager.GetFreeTerritories()];
	private static List<Territory> UnclaimedTerritories(IEnumerable<Territory> territories) => [..territories.Where(t => t.Owner == null)];

    // Enemy Identification //

	private bool IsEnemy(Territory territory) => territory.Owner != null && territory.Owner != this;
	private IEnumerable<Territory> EnemyTerritories() => manager.Territories.Values.Where(IsEnemy);
	private IEnumerable<IGrouping<Player, Territory>> EnemyGroups() => EnemyTerritories().GroupBy(t => t.Owner);
	private int EnemyNeighbours(Territory territory) => territory.neighbours.Count(IsEnemy);

	private List<Territory> EnemyFrontier() {
		return [.. OwnedTerritories().SelectMany(t => t.neighbours).Where(IsEnemy).Distinct()];
	}

	private bool IsHeldByOpponent(Region region) {
		Player first = region.Territories.FirstOrDefault()?.Owner;
		return first != null && first != this && region.Territories.All(t => t.Owner == first);
	}

    // Region Identification //

	private float RegionFractionalOwnership(Region region) {
        if (region.Territories.Count == 0) return 0f;
        return (float)region.Territories.Count(t => t.Owner == this) / region.Territories.Count;
	}

	private float RegionPriority(Region region) {

		List<Territory> owned = [..region.Territories.Where(t => t.Owner == this)];
		if (owned.Count == 0) return 0;

		float ownership = RegionFractionalOwnership(region);
		float held_bonus = ownership == 1f ? REGION_HELD_BONUS : 0f;
		float smallness = REGION_SMALLNESS_WEIGHT / region.Territories.Count;
		float avg_troops = (float)owned.Sum(t => t.troop_count) / owned.Count;
		float low_troop = REGION_LOW_TROOP_WEIGHT * ownership / Math.Max(1f, avg_troops);
		float bonus_value = REGION_BONUS_WEIGHT * region.bonus / region.Territories.Count;

		return (ownership * REGION_OWNERSHIP_WEIGHT) + held_bonus + smallness + low_troop + bonus_value;
	}

    // Territory Scoring //

	private int OwnedNeighbourScore(Territory territory, int depth) {
		if (depth < 1) return 0;
		return territory.neighbours.Sum(n => (n.Owner == this ? 1 : 0) + OwnedNeighbourScore(n, depth - 1));
	}

	private float ThreatScore(Territory territory) {
		
        if (territory.Owner != this || territory.neighbours.Count == 0)
			return 0;

		float ownership = RegionFractionalOwnership(territory.region);
		float region_bonus = ownership == 1f
			? IP_HOLD_BONUS_THREAT + IP_BONUS_THREAT_WEIGHT * territory.region.bonus
			: IP_PARTIAL_BONUS_THREAT * ownership;

		List<Territory> enemies = territory.neighbours.Where(IsEnemy).ToList();
        float cohesion = 0.5f;
        if (enemies.Count != 0)
		    cohesion = (float)enemies.GroupBy(n => n.Owner).Average(g => g.Count()) / territory.neighbours.Count;
		float attack_troops = enemies.Sum(n => Math.Max(0, n.troop_count - 1));

		return enemies.Count * cohesion + region_bonus + attack_troops - territory.troop_count;
	}

	private Territory ThreatenedBorder() {
		return OwnedTerritories().Where(t => t.neighbours.Any(n => n.Owner != t.Owner)).MaxBy(ThreatScore);
	}

    // Targets //

	private Territory CentralTerritory() {
		return OwnedTerritories().MaxBy(t => (RegionPriority(t.region), OwnedNeighbourScore(t, 1), OwnedNeighbourScore(t, 2)));
	}

	private List<Territory> ConsolidationTargets(bool claimancy) {
		
        List<Territory> priority = [.. OwnedTerritories()
			.GroupBy(t => t.region)
			.OrderByDescending(g => RegionPriority(g.Key))
			.ThenByDescending(g => g.Count())
			.SelectMany(g => GameManager.Shuffle(g.ToList()))];

		IEnumerable<Territory> neighbours = priority
			.SelectMany(t => GameManager.Shuffle(t.neighbours.Where(n => n.region == t.region).ToList()))
			.Concat(priority.SelectMany(t => t.neighbours));

		return [..neighbours.Distinct().Where(n => claimancy ? n.Owner == null : n.Owner != this)];
	}

	private Territory ReinforcementTarget() {
		return ConsolidationTargets(false)
			.SelectMany(target => target.neighbours.Where(n => n.Owner == this).OrderBy(n => n.troop_count))
			.Distinct()
			.MaxBy(n => RegionPriority(n.region));
	}

    private Territory PickAtRandom(List<Territory> territories) => territories[random.Next(0, territories.Count())];
}