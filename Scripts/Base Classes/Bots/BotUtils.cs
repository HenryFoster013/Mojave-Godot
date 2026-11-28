using MojaveGodot;

namespace Mojave;

public static class BotUtils {

	// ----- // AI DELAYS // ----- //

	public const bool FAST_MODE = GodotUtils.FAST_BOTS;
	public const float FAST_DELAY = 0.01f;

	public const float DELAY_CLAIM             = FAST_MODE ? FAST_DELAY : 0.10f;   // Seconds a bot waits before claiming a territory
	public const float DELAY_INITIAL_PLACEMENT = FAST_MODE ? FAST_DELAY : 0.1f;   // Seconds a bot waits before placing an initial troop
	public const float DELAY_TURN_START        = FAST_MODE ? FAST_DELAY : 1.00f;   // Seconds a bot waits before planning its turn
	public const float DELAY_PLACEMENT         = FAST_MODE ? FAST_DELAY : 1.00f;   // Seconds a bot pauses before each troop placement
	public const float DELAY_ATTACK            = FAST_MODE ? FAST_DELAY : 1.00f;   // Seconds a bot pauses before each attack
	public const float DELAY_FORTIFY           = FAST_MODE ? FAST_DELAY : 1.00f;   // Seconds a bot waits before ending its fortify phase
	public const float DELAY_PHASE_SKIP        = FAST_MODE ? FAST_DELAY : 1.00f;   // Seconds a bot waits before skipping a phase

	// ----- // AI DEFAULTS // ----- //

	// Claimants //
	// Chances are weights rolled against C_TOTAL_DECISION_CHANCE (currently 100, so they read as percentages).
	// Each roll in RequestClaim is made independently, so the effective odds are lower than the raw values.

	public const int C_MISTAKE_CHANCE             = 5;  // Chance to claim a completely random free territory, giving bots a human-like slip
	public const int C_CONSOLIDATION_CHANCE       = 60; // Chance to claim a free territory next to ones we already own (preferring our best region)
	public const int C_DISRUPTION_CHANCE          = 35; // Chance to claim a free territory next to an opponent to break up their area; only counts towards the total, as disruption is the fallback
	public const int C_IMMENENT_DISRUPTION_CHANCE = 60; // Chance to claim a free territory that an opponent needs to complete a region (rolled against the total, so 60 = 60%)
	public const int C_TOTAL_DECISION_CHANCE      = C_MISTAKE_CHANCE + C_CONSOLIDATION_CHANCE + C_DISRUPTION_CHANCE; // Upper bound of the claim dice roll

	// Initial Placements //
	// The IP_*_CHANCE values are weights rolled against IP_TOTAL_DECISION_CHANCE (currently 100).

	public const int   IP_CONSOLIDATION_CHANCE  = 45;    // Chance to reinforce our most central territory, building up one strong area
	public const int   IP_DEFENSIVE_CHANCE      = 10;    // Chance to reinforce our most threatened border territory
	public const int   IP_OFFENSIVE_CHANCE      = 45;    // Chance to reinforce a territory that borders a target we want to attack
	public const int   IP_TOTAL_DECISION_CHANCE = IP_CONSOLIDATION_CHANCE + IP_DEFENSIVE_CHANCE + IP_OFFENSIVE_CHANCE; // Upper bound of the placement dice roll
	public const float IP_HOLD_BONUS_THREAT     = 3f;    // Flat threat added to every territory in a region we fully own, since losing one breaks the bonus
	public const float IP_PARTIAL_BONUS_THREAT  = 1.5f;  // Threat added to territories in a region we partly own, multiplied by the fraction of the region we hold
	public const float IP_BONUS_THREAT_WEIGHT   = 0.5f;  // Extra threat per point of region.bonus on territories in a fully held region, so valuable regions are defended first

	// Region bias //
	// These feed RegionPriority, which ranks how much we want to invest in each region.

	public const float REGION_OWNERSHIP_WEIGHT = 10f; // Multiplied by the fraction of the region we own; the main driver, favouring regions we are close to completing
	public const float REGION_HELD_BONUS       = 6f;  // Flat bonus when we own every territory in the region
	public const float REGION_SMALLNESS_WEIGHT = 1.5f;// Divided by the region's territory count, so smaller regions (easier to take and hold) score higher; kept low so big regions stay attractive
	public const float REGION_LOW_TROOP_WEIGHT = 3f;  // Scaled by ownership and divided by average troops per owned territory, so thinly defended regions get priority
	public const float REGION_BONUS_WEIGHT     = 2f;  // Multiplied by region.bonus per territory, so high-value, compact regions score higher

	// Objectives //
	// Plans are valued in points, roughly one point per troop of value. Chances are probabilities from zero to one.

	public const float OBJ_MIN_CONQUEST_CHANCE   = 0.5f;  // Chance an attack must reach before we fund it with placements
	public const int   OBJ_MAX_FUNDING_PER_STEP  = 15;    // Most troops placed to make a single attack viable
	public const int   OBJ_REGION_MAX_MISSING    = 5;     // ConquerRegion only considers regions missing at most this many pieces
	public const int   OBJ_WIPE_MAX_TERRITORIES  = 6;     // ConquerPlayer only considers opponents holding at most this many territories
	public const int   OBJ_WEAKEN_MAX_STEPS      = 6;     // Longest chain WeakenPlayer plans
	public const int   OBJ_WEAKEN_MAX_SEEDS      = 6;     // Extra WeakenPlayer chains planned per opponent, each seeded from a different border territory, so several chains can run in one turn
	public const int   OBJ_CHAOS_MAX_STEPS       = 6;     // Longest chain InvokeChaos plans
	public const int   OBJ_POCKET_GARRISON       = 1;     // Troops a PocketRegion conquest must keep on the conquered territory
	public const float OBJ_SAFE_DEFENSE_CHANCE   = 0.4f;  // Chance an opponent may take a threatened territory before we garrison it
	public const int   OBJ_SETTLE_GARRISON       = 2;     // Troops we want on each exposed territory of a region we own
	public const int   OBJ_RESERVE_GARRISON      = 4;     // Troops we want on our most exposed staging territory
	public const float OBJ_FUTURE_DISCOUNT       = 0.6f;  // Share of an attack's value kept when we only stage troops for it
	public const float OBJ_COST_SOFTENING        = 3f;    // Added to an objective's recruit cost when ranking by value per troop, so big pushes can compete with cheap ones

	public const float OBJ_TERRITORY_VALUE       = 2f;    // Points for conquering a territory
	public const float OBJ_BONUS_VALUE           = 3f;    // Points per bonus point of a region we complete
	public const float OBJ_DENIAL_VALUE          = 2f;    // Points per bonus point of an opponent's region we break
	public const float OBJ_ELIMINATION_VALUE     = 5f;    // Points for taking an opponent's last territory
	public const float OBJ_FOOTHOLD_VALUE        = 2f;    // Extra points for a conquest we keep garrisoned
	public const float OBJ_ENEMY_TROOP_VALUE     = 0.4f;  // Points per enemy troop we expect to destroy
	public const float OBJ_LOSS_COST             = 0.3f;  // Points per troop we expect to lose
	public const float OBJ_SETTLE_VALUE          = 0.25f; // Points per bonus point of a region we own, scaled by the share we hold
	public const float OBJ_RESERVE_VALUE         = 0.2f;  // Points per troop placed on our staging territory

}