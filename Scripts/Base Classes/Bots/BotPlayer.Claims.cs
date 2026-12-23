namespace Mojave;

/*
    This file manages the aspects of the class used in initially claiming territories.
    It aims to expand its area in a sensible fashion, consolidating territories when possible.
    It also aims to disrupt enemies from becoming too powerful.
*/

public partial class BotPlayer : Player {

	public override async void RequestClaim() {
		await Task.Delay(TimeSpan.FromSeconds(DELAY_CLAIM));
		manager.SpeakClaim(this, ChooseClaim());
	}

	private Territory ChooseClaim() {
		List<Territory> our_pieces = UnclaimedTerritories(manager.GetMissingRegionPieces(this));
		if (our_pieces.Count > 0)
			return PickAtRandom(our_pieces);

		List<Territory> their_pieces = UnclaimedTerritories(manager.GetOtherMissingRegionPieces(this));
		if (their_pieces.Count > 0 && random.Next(C_TOTAL_DECISION_CHANCE) < C_IMMENENT_DISRUPTION_CHANCE)
			return PickAtRandom(their_pieces);

		if (manager.GetPlayerTerritories(this).Count == 0 || random.Next(C_TOTAL_DECISION_CHANCE) < C_MISTAKE_CHANCE)
			return RandomFreeTerritory();

		if (random.Next(C_TOTAL_DECISION_CHANCE) < C_MISTAKE_CHANCE + C_CONSOLIDATION_CHANCE)
			return ConsolidationTargets(true).FirstOrDefault() ?? RandomFreeTerritory();

		return DisruptiveFreeTerritory() ?? RandomFreeTerritory();
	}

	private Territory RandomFreeTerritory() => PickAtRandom(FreeTerritories());
	private Territory DisruptiveFreeTerritory() => GameManager.Shuffle(FreeTerritories()).FirstOrDefault(t => t.neighbours.Any(IsEnemy));
}
