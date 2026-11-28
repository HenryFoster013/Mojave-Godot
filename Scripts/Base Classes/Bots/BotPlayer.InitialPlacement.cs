namespace Mojave;

/*
	This part of the class manages the initial placement round at the start of the game.
	It chooses to either balance the board by placing troops opposing groups of enemy troops on the border;
	build up on the border or to build up a surplus on a central territory.
*/

public partial class BotPlayer : Player {

	private Territory ip_buffered_central_territory;

	public override async void RequestPlacement() {
		await Task.Delay(TimeSpan.FromSeconds(INITIAL_PLACEMENT_DELAY));
		manager.SpeakInitialPlacement(this, ChoosePlacement());
	}

	private Territory ChoosePlacement() {

		int roll = random.Next(IP_TOTAL_DECISION_CHANCE);

		if (roll < IP_CONSOLIDATION_CHANCE) return ip_buffered_central_territory;
		if (roll < IP_CONSOLIDATION_CHANCE + IP_DEFENSIVE_CHANCE) return ThreatenedBorder();
		return ReinforcementTarget();
	}

	private void InitialPlacementStarted() {
		ip_buffered_central_territory = CentralTerritory();
	}
}
