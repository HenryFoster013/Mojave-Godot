namespace Mojave;

/*
    The following object represents the bots current goal for this round.
    There are different types and stores of potential information:
    - desired_placements: The territories to place at and their cost.
    - reserves_expended: Existing troop reserves used by this objective (must not collide with other objectives).
    - desired_attack_order: The ideal attack sequence.
*/

public class BotObjective {

    // --------- // ---------- // Type // ---------- // ---------- //

    public ObjectiveType type { get; }

	public enum ObjectiveType {

		ConquerRegion,       // There is an opportunity to secure a region bonus
		ConquerPlayer,       // There is an opportunity to wipe a player off the map
		Settle,              // The player owns an area of land that is sparesely defended (particularily if its a region)
		BreakRegion,         // The player has an opportunity to break a bots completion bonus
		WeakenPlayer,        // The player borders / has an easy route to a powerful opponent that it can break several bonuses / destroy pockets from
		InvokeChaos,         // The player has the opportunity to march in one long line to disrupt several regions
		PreventRegion,       // The player holds land in a region that is under threat and should place forces there to prevent an opponent getting the bonus
		CompleteRegion,      // The player has an opportunity to complete a region
		BuildReserve,        // The player has relatively low reserves
		BuildOpposingForce,  // The player sees an opportunity to build a reserve of troops near a border for future conquest it is currently too weak to achieve
		PocketRegion,        // The player sees an opportunity to break and sit in a region to steal a bonus and prevent long term completion
	}

    // --------- // ---------- // Stores // ---------- // ---------- //

    // ----- // Costs // ----- //
	
	public float value {get; private set;}
	public int total_recruit_cost => desired_placements.Values.Sum();

	public readonly Dictionary<Territory, int> desired_placements = [];
	public readonly List<Territory> reserves_expended = [];
	public readonly List<(Territory source, Territory target)> desired_attack_order = [];

    // --------- // ---------- // Instantiation // ---------- // ---------- //

    public BotObjective(ObjectiveType objective_type, float objective_value) {
		type = objective_type;
		value = objective_value;
	}

    // --------- // ---------- // Collisions // ---------- // ---------- //

    public bool CollidesWith(BotObjective other) =>
		reserves_expended.Any(other.reserves_expended.Contains)
		|| desired_placements.Keys.Any(other.desired_placements.ContainsKey)
		|| desired_attack_order.Select(step => step.target).Intersect(other.desired_attack_order.Select(step => step.target)).Any();

    // --------- // ---------- // Additional Recruits // ---------- // ---------- //

    public int additional_gifted_recruits;

    public bool AcceptsAdditionalRecruits() => type 
        is ObjectiveType.ConquerRegion 
        or ObjectiveType.ConquerPlayer 
        or ObjectiveType.PreventRegion
		or ObjectiveType.CompleteRegion 
        or ObjectiveType.BuildReserve 
        or ObjectiveType.BuildOpposingForce
		or ObjectiveType.PocketRegion;

	public Territory additional_placement_target => 
        desired_attack_order.Count > 0 ? desired_attack_order[0].source : desired_placements.MaxBy(p => p.Value).Key;
}