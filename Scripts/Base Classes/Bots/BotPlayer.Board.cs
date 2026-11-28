namespace Mojave;

public partial class BotPlayer : Player {

	// BOT_COMMENT: Returns the territories this bot owns as a list.
	private List<Territory> OwnedTerritories() => [.. manager.GetPlayerTerritories(this)];

	// BOT_COMMENT: Returns the unclaimed territories as a list.
	private List<Territory> FreeTerritories() => [.. manager.GetFreeTerritories()];

	// BOT_COMMENT: Returns the territories from the sequence that nobody owns, as a list.
	private static List<Territory> Free(IEnumerable<Territory> territories) => [.. territories.Where(t => t.Owner == null)];

	// BOT_COMMENT: Returns a random element of the list.
	private T Pick<T>(List<T> items) => items[random.Next(items.Count)];

	// BOT_COMMENT: Returns whether a territory belongs to an opponent, meaning someone other than this bot. Unclaimed territories are not enemies.
	private bool IsEnemy(Territory territory) => territory.Owner != null && territory.Owner != this;

	// BOT_COMMENT: Returns every opponent-owned territory on the board.
	private IEnumerable<Territory> EnemyTerritories() => manager.Territories.Values.Where(IsEnemy);

	// BOT_COMMENT: Returns the opponent-owned territories on the board, grouped by owner.
	private IEnumerable<IGrouping<Player, Territory>> EnemyGroups() => EnemyTerritories().GroupBy(t => t.Owner);

	// BOT_COMMENT: Counts how many of a territory's neighbours belong to opponents.
	private int EnemyNeighbours(Territory territory) => territory.neighbours.Count(IsEnemy);

	// BOT_COMMENT: Returns the distinct opponent territories that border one of ours.
	private List<Territory> EnemyFrontier() => [.. OwnedTerritories().SelectMany(t => t.neighbours).Where(IsEnemy).Distinct()];

	// BOT_COMMENT: Returns whether one opponent owns every territory in the region.
	private bool IsHeldByOpponent(Region region) {
		Player first = region.Territories.FirstOrDefault()?.Owner;
		return first != null && first != this && region.Territories.All(t => t.Owner == first);
	}

	// BOT_COMMENT: Returns the fraction of a region's territories this bot owns, from 0 to 1.
	private float Ownership(Region region) =>
		region.Territories.Count == 0 ? 0f : (float)region.Territories.Count(t => t.Owner == this) / region.Territories.Count;

	// BOT_COMMENT: Returns how much this bot wants to invest in a region. Rewards owning most of it (plus a bonus for owning all of it), smaller regions, thin defence per owned territory, and a high bonus per territory. Returns 0 if we own nothing in it.
	private float RegionPriority(Region region) {
		List<Territory> owned = [.. region.Territories.Where(t => t.Owner == this)];
		if (owned.Count == 0)
			return 0;

		float ownership = Ownership(region);
		float held_bonus = ownership == 1f ? REGION_HELD_BONUS : 0f;
		float smallness = REGION_SMALLNESS_WEIGHT / region.Territories.Count;
		float avg_troops = (float)owned.Sum(t => t.troop_count) / owned.Count;
		float low_troop = REGION_LOW_TROOP_WEIGHT * ownership / Math.Max(1f, avg_troops);
		float bonus_value = REGION_BONUS_WEIGHT * region.bonus / region.Territories.Count;

		return (ownership * REGION_OWNERSHIP_WEIGHT) + held_bonus + smallness + low_troop + bonus_value;
	}

	// BOT_COMMENT: Counts this bot's territories within the given number of steps of a territory, adding one for each owned neighbour and recursing outward to that depth.
	private int OwnedNeighbourScore(Territory territory, int depth) {
		if (depth < 1)
			return 0;
		return territory.neighbours.Sum(n => (n.Owner == this ? 1 : 0) + OwnedNeighbourScore(n, depth - 1));
	}

	// BOT_COMMENT: Scores how exposed one of our territories is; higher means more likely to be lost. Adds the enemy neighbours (weighted by how concentrated they are), a bonus for the region's value (larger when we hold all of it), and enemy troops that could attack it net of our own garrison. Returns 0 for territories we do not own.
	private float ThreatScore(Territory territory) {
		if (territory.Owner != this || territory.neighbours.Count == 0)
			return 0;

		float ownership = Ownership(territory.region);
		float region_bonus = ownership == 1f
			? IP_HOLD_BONUS_THREAT + IP_BONUS_THREAT_WEIGHT * territory.region.bonus
			: IP_PARTIAL_BONUS_THREAT * ownership;

		List<Territory> enemies = territory.neighbours.Where(IsEnemy).ToList();
		float cohesion = enemies.Count == 0
			? 0.5f
			: (float)enemies.GroupBy(n => n.Owner).Average(g => g.Count()) / territory.neighbours.Count;
		float attack_troops = enemies.Sum(n => Math.Max(0, n.troop_count - 1));

		return enemies.Count * cohesion + region_bonus + attack_troops - territory.troop_count;
	}

	// BOT_COMMENT: Returns our most threatened territory that borders another owner, or null if there is none.
	private Territory ThreatenedBorder() =>
		OwnedTerritories().Where(t => t.neighbours.Any(n => n.Owner != t.Owner)).MaxBy(ThreatScore);

	// BOT_COMMENT: Returns our most central territory: highest region priority first, then most owned neighbours within one step, then within two. Returns null if we own nothing.
	private Territory CentralTerritory() =>
		OwnedTerritories().MaxBy(t => (RegionPriority(t.region), OwnedNeighbourScore(t, 1), OwnedNeighbourScore(t, 2)));

	// BOT_COMMENT: Returns the territories next to our territories that we should move toward, in priority order. Territories in the same region as the owned territory come first, and each group is shuffled. With claimancy on the targets are unclaimed territories; otherwise they are territories we do not own.
	private List<Territory> ConsolidationTargets(bool claimancy) {
		List<Territory> priority = [.. OwnedTerritories()
			.GroupBy(t => t.region)
			.OrderByDescending(g => RegionPriority(g.Key))
			.ThenByDescending(g => g.Count())
			.SelectMany(g => GameManager.Shuffle(g.ToList()))];

		IEnumerable<Territory> neighbours = priority
			.SelectMany(t => GameManager.Shuffle(t.neighbours.Where(n => n.region == t.region).ToList()))
			.Concat(priority.SelectMany(t => t.neighbours));

		return [.. neighbours.Distinct().Where(n => claimancy ? n.Owner == null : n.Owner != this)];
	}

	// BOT_COMMENT: Returns the territory we own next to a consolidation target that sits in the highest-priority region, or null if there is none.
	private Territory ReinforcementTarget() =>
		ConsolidationTargets(false)
			.SelectMany(target => target.neighbours.Where(n => n.Owner == this).OrderBy(n => n.troop_count))
			.Distinct()
			.MaxBy(n => RegionPriority(n.region));
}
