using System;

namespace RO.Party
{
    public enum TPhase { Ready, Turn, TurnEnd, End }

    /// Tabu (beta): Kırmızı ve Mavi takım sırayla anlatır. Anlatıcı telefonu tutar, karttaki kelimeyi
    /// yasaklı beş kelimeyi söylemeden takımına anlatır. Doğru +1, Tabu −1, pas her turda 3 kez.
    /// Her takım TurnsPerTeam kez anlatır; anlatıcı her turda takımın bir sonraki oyuncusuna geçer.
    public class TabuSim
    {
        public const float TurnSeconds = 60f;
        public const int Passes = 3, TurnsPerTeam = 4;
        public static readonly string[] TeamNames = { "Kırmızı", "Mavi" };

        public readonly int players, perTeam;
        public readonly int[] scores = new int[2];
        readonly int[] deck;
        readonly int[] narrator = new int[2];
        int deckPos;

        public TPhase phase = TPhase.Ready;
        public int team, turn, passesLeft, card = -1, turnCorrect, turnTaboo;
        public float timeLeft;
        public int winner = -1;   // -1 berabere ya da bitmedi

        public event Action<string> Sound;   // "good", "bad", "pass", "tick", "end", "win"

        public TabuSim(int players, int seed)
        {
            this.players = Math.Max(4, players - players % 2);
            perTeam = this.players / 2;
            deck = new int[TabuWords.Cards.Length];
            for (int i = 0; i < deck.Length; i++) deck[i] = i;
            var rnd = new Random(seed);
            for (int i = deck.Length - 1; i > 0; i--) { int j = rnd.Next(i + 1); (deck[i], deck[j]) = (deck[j], deck[i]); }
        }

        public string[] Card => card >= 0 ? TabuWords.Cards[card] : null;
        public int Narrator => narrator[team] + 1;
        public int TotalTurns => TurnsPerTeam * 2;

        /// Hazır ekranındaki "Başla".
        public void StartTurn()
        {
            if (phase != TPhase.Ready) return;
            phase = TPhase.Turn;
            timeLeft = TurnSeconds;
            passesLeft = Passes;
            turnCorrect = turnTaboo = 0;
            Next();
        }

        void Next()
        {
            card = deck[deckPos % deck.Length];
            deckPos++;
        }

        public void Step(float dt)
        {
            if (phase != TPhase.Turn) return;
            float before = timeLeft;
            timeLeft -= dt;
            if (timeLeft <= 10 && Math.Ceiling(timeLeft) != Math.Ceiling(before)) Sound?.Invoke("tick");
            if (timeLeft <= 0) EndTurn();
        }

        public void Correct() { if (phase != TPhase.Turn) return; scores[team]++; turnCorrect++; Sound?.Invoke("good"); Next(); }
        public void Taboo() { if (phase != TPhase.Turn) return; scores[team]--; turnTaboo++; Sound?.Invoke("bad"); Next(); }

        public bool Pass()
        {
            if (phase != TPhase.Turn || passesLeft <= 0) return false;
            passesLeft--;
            Sound?.Invoke("pass");
            Next();
            return true;
        }

        void EndTurn()
        {
            timeLeft = 0;
            card = -1;
            turn++;
            if (turn >= TotalTurns)
            {
                phase = TPhase.End;
                winner = scores[0] == scores[1] ? -1 : scores[0] > scores[1] ? 0 : 1;
                Sound?.Invoke("win");
                return;
            }
            phase = TPhase.TurnEnd;
            Sound?.Invoke("end");
        }

        /// Tur özeti ekranındaki "Devam": sıra diğer takıma, o takımın bir sonraki anlatıcısına geçer.
        public void Continue()
        {
            if (phase != TPhase.TurnEnd) return;
            narrator[team] = (narrator[team] + 1) % perTeam;
            team = 1 - team;
            phase = TPhase.Ready;
        }

        /// Süre bitmeden turu bitirmek için (test ve "turu bitir" düğmesi).
        public void FinishTurnNow() { if (phase == TPhase.Turn) EndTurn(); }
    }
}
