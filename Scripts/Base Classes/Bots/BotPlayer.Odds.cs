namespace Mojave;
using System.Collections.Concurrent;

/*
    'BuildRoundOdds' creates a table for the odds from individual dice rolls.
    'Odds' returns the chances of a blitz attack.
    The Odds themselves are stored in a struct 'Outcome'.

    AttackerLosses is the expected loss over every result, including failed attacks where the whole stack dies.
    LossesIfWon is the expected loss given that the attack succeeds, which is what a conquering stack really has left.
*/

public partial class BotPlayer : Player {

    private readonly record struct Outcome(float Chance, float AttackerLosses, float DefenderLosses, float WinningLosses) {
        public float LossesIfWon => Chance > 0f ? WinningLosses / Chance : 0f;
    }

    private static readonly ConcurrentDictionary<(int, int), Outcome> blitz_odds = [];
    private static readonly Dictionary<(int, int), float[]> round_odds = BuildRoundOdds();

    private static Dictionary<(int, int), float[]> BuildRoundOdds() {
        Dictionary<(int, int), float[]> table = [];
        for (int attack_dice = 1; attack_dice <= 3; attack_dice++) {
            for (int defence_dice = 1; defence_dice <= 2; defence_dice++)
                table[(attack_dice, defence_dice)] = RoundOdds(attack_dice, defence_dice);
        }
        return table;
    }

    private static float[] RoundOdds(int attack_dice, int defence_dice) {

        int pairs = Math.Min(attack_dice, defence_dice);
        int rolls = (int)Math.Pow(6, attack_dice + defence_dice);

        float[] distribution = new float[pairs + 1];
        
        int[] attack = new int[attack_dice];
        int[] defence = new int[defence_dice];

        for (int roll = 0; roll < rolls; roll++) {
            
            int rest = roll;
            
            for (int i = 0; i < attack_dice; i++) {
                attack[i] = rest % 6 + 1;
                rest /= 6;
            }
            
            for (int i = 0; i < defence_dice; i++) {
                defence[i] = rest % 6 + 1;
                rest /= 6;
            }

            Array.Sort(attack, (a, b) => b.CompareTo(a));
            Array.Sort(defence, (a, b) => b.CompareTo(a));

            int attacker_losses = 0;

            for (int i = 0; i < pairs; i++) {
                if (attack[i] <= defence[i])
                    attacker_losses++;
            }

            distribution[attacker_losses] += 1f / rolls;
        }
        return distribution;
    }

    private static Outcome Odds(int attackers, int defenders) {

        if (defenders < 1) return new Outcome(1f, 0f, 0f, 0f);
        if (attackers < 2) return new Outcome(0f, 0f, 0f, 0f);

        if (blitz_odds.TryGetValue((attackers, defenders), out Outcome cached)) return cached;

        int attack_dice = Math.Min(3, attackers - MIN_TROOPS);
        int defence_dice = Math.Min(2, defenders);

        int pairs = Math.Min(attack_dice, defence_dice);
        float[] distribution = round_odds[(attack_dice, defence_dice)];

        float chance = 0f, attacker_losses = 0f, defender_losses = 0f, winning_losses = 0f;
        for (int lost = 0; lost <= pairs; lost++) {
            int defenders_lost = pairs - lost;
            Outcome next = Odds(attackers - lost, defenders - defenders_lost);
            chance += distribution[lost] * next.Chance;
            attacker_losses += distribution[lost] * (lost + next.AttackerLosses);
            defender_losses += distribution[lost] * (defenders_lost + next.DefenderLosses);
            winning_losses += distribution[lost] * (lost * next.Chance + next.WinningLosses);
        }

        Outcome result = new(chance, attacker_losses, defender_losses, winning_losses);
        blitz_odds[(attackers, defenders)] = result;
        return result;
    }
}