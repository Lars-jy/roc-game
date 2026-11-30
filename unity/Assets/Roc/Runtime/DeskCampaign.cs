using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Roc
{
    [Serializable]
    public sealed class DeskLedgerEntry
    {
        public int month;
        public int day;
        public string text;
        public string type;
        public int amount;
        public int cashDelta;
    }

    [Serializable]
    public sealed class DeskLot
    {
        public int month;
        public int remaining;
    }

    [Serializable]
    public sealed class DeskCrisis
    {
        public int month;
        public int checkpoint;
        public int noticedDay;
    }

    [Serializable]
    public sealed class DeskExitRequest
    {
        public int month;
        public int amount;
        public int received;
        public int quote;
        public bool approved;
        public string reason;
    }

    [Serializable]
    public sealed class DeskCampaign
    {
        public const int ClearReward = 60000;
        public const int InitialCash = 1000000;
        public static readonly string[] MonthTitles = {
            "初步信任", "核对经营与合同", "追查账户与资金", "付款链与调查总结"
        };
        public static readonly string[][] Documents = {
            new[] { "D04" }, new[] { "D05", "D09", "D12A" },
            new[] { "D06", "D07", "D08", "D13" }, new[] { "D10", "D11" }
        };
        static readonly int[] Days = { 30, 31, 30, 31 };
        static readonly CultureInfo Cn = CultureInfo.GetCultureInfo("zh-CN");

        public string seed;
        public int month = 4;
        public int day = 1;
        public int cash = InitialCash;
        public int principal;
        public int totalInterest;
        public int totalInvested;
        public int totalReturned;
        public int totalLoss;
        public int unpaidInterest;
        public int earnedTiles;
        public long principalDays;
        public bool[] boardPaid = new bool[4];
        public List<DeskLedgerEntry> ledger = new List<DeskLedgerEntry>();
        public List<DeskLot> lots = new List<DeskLot>();
        public List<DeskCrisis> crises = new List<DeskCrisis>();
        public List<DeskExitRequest> exits = new List<DeskExitRequest>();
        public List<string> delivered = new List<string>();
        public List<int> readCrisisMonths = new List<int>();
        public int sinceLastDocument;
        public int attempt;
        public bool cashOnly;
        public bool attemptPaid;
        public int privateOfferMonth;
        public int privateOfferDecision;
        public DeskBoardState board;

        int MonthIndex => month - 4;
        public int TotalEarnings => totalInterest + earnedTiles;
        public int Quotes => 60 + (int)(FinanceHash(seed + "|quote|" + MonthIndex) % 31);
        public bool ThisMonthCrisis => crises.Any(notice => notice.month == month && notice.noticedDay > 0);
        public bool PrivateOfferPending => privateOfferMonth == month && privateOfferDecision == 0;
        public int DocumentCap => Documents.Take(MonthIndex + 1).Sum(group => group.Length);
        public bool CanResumeInvestigation => day == 2 && delivered.Count < DocumentCap &&
            (cashOnly || board.status != DeskBoardStatus.Playing);
        public bool CanExit => day == 1 && principal > 0 &&
            lots.Any(lot => lot.month == month - 1 && lot.remaining > 0) && exits.All(exit => exit.month != month);

        public static string Money(int cents) => (cents / 100m).ToString("#,0.##", Cn);

        public static bool ParseCents(string text, out int cents)
        {
            cents = 0;
            if (!decimal.TryParse(text?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amount))
                return false;
            if (amount < 0 || amount > 10000000m || decimal.Truncate(amount * 100) != amount * 100) return false;
            cents = (int)(amount * 100);
            return true;
        }

        static uint Hash(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char ch in text) hash = (hash ^ ch) * 16777619;
                hash ^= hash >> 16;
                hash *= 0x7feb352d;
                return hash ^ (hash >> 15);
            }
        }

        static uint FinanceHash(string text)
        {
            unchecked
            {
                uint hash = Hash(text) * 0x846ca68b;
                return hash ^ (hash >> 16);
            }
        }

        static T[] Shuffle<T>(T[] source, string key)
        {
            var values = (T[])source.Clone();
            uint random = Hash(key);
            for (var i = values.Length - 1; i > 0; i--)
            {
                random = unchecked(random * 1664525 + 1013904223);
                int index = (int)(random % (uint)(i + 1));
                var temp = values[i];
                values[i] = values[index];
                values[index] = temp;
            }
            return values;
        }

        public static DeskCampaign Create(string seed, int month = 4, int startingCash = InitialCash)
        {
            var state = new DeskCampaign { seed = seed, month = month, cash = startingCash };
            int count = 1 + (int)(Hash(seed + "|crisis-count") % 2);
            foreach (int ci in Shuffle(new[] { 0, 1, 2, 3 }, seed + "|crisis-months").Take(count).OrderBy(m => m))
                state.crises.Add(new DeskCrisis { month = ci + 4, checkpoint = (int)(Hash(seed + "|crisis-stage|" + ci) % 3) });
            state.NewBoard(out _);
            state.TriggerCrisis(0);
            return state;
        }

        public static bool Valid(DeskCampaign data)
        {
            return data != null && !string.IsNullOrEmpty(data.seed) && data.month >= 4 && data.month <= 7 &&
                (data.day == 1 || data.day == 2) && data.cash >= 0 && data.principal >= 0 &&
                data.boardPaid != null && data.boardPaid.Length == 4 &&
                data.ledger != null && data.lots != null && data.exits != null && data.crises != null &&
                data.lots.Sum(lot => (long)lot.remaining) == data.principal && data.delivered != null &&
                data.delivered.Distinct().Count() == data.delivered.Count && DeskBoardRules.Valid(data.board);
        }

        void Entry(string kind, string text, int amount = 0, int cashDelta = 0)
        {
            cash += cashDelta;
            ledger.Add(new DeskLedgerEntry {
                month = month, day = day, type = kind, text = text, amount = amount, cashDelta = cashDelta
            });
        }

        void TriggerCrisis(int checkpoint)
        {
            var notice = crises.Find(planned => planned.month == month && planned.checkpoint == checkpoint);
            if (notice == null || notice.noticedDay != 0) return;
            notice.noticedDay = day;
            Entry("crisis", "本月阶段性付款延期");
        }

        void BankPurchase(int amount, string description)
        {
            if (amount == 0) return;
            Entry("invest", description, amount, -amount);
            principal += amount;
            totalInvested += amount;
            lots.Add(new DeskLot { month = month, remaining = amount });
        }

        public bool Begin(int amount)
        {
            if (day != 1 || amount < 0 || amount > cash) return false;
            BankPurchase(amount, "认购转出");
            EnterInvestigation();
            return true;
        }

        public bool DecidePrivate(int amount)
        {
            if (!PrivateOfferPending || amount < 0 || amount > cash) return false;
            BankPurchase(amount, "私人认购转出");
            privateOfferDecision = amount == 0 ? 2 : 1;
            return true;
        }

        public bool OfferPrivate()
        {
            if (day != 2 || privateOfferMonth != 0) return false;
            privateOfferMonth = month;
            return true;
        }

        void EnterInvestigation()
        {
            principalDays = principal;
            day = 2;
            TriggerCrisis(1);
        }

        static int Ratio(long numerator, int denominator) => (int)((numerator + denominator / 2) / denominator);

        public DeskExitRequest ApplyExit(int amount, string reason)
        {
            if (!CanExit || amount <= 0 || amount > principal || string.IsNullOrWhiteSpace(reason) ||
                reason.Length > 2000) return null;

            bool approved = FinanceHash(seed + "|approval|" + MonthIndex) % 100 < 40;
            int quote = Quotes;
            var request = new DeskExitRequest {
                month = month, amount = amount, approved = approved, quote = quote, reason = reason.Trim(),
                received = approved ? Ratio((long)amount * quote, 100) : 0
            };
            exits.Add(request);
            if (approved)
            {
                int outstanding = amount;
                foreach (var lot in lots)
                {
                    var used = Math.Min(outstanding, lot.remaining);
                    lot.remaining -= used;
                    outstanding -= used;
                    if (outstanding == 0) break;
                }
                principal -= amount;
                totalReturned += request.received;
                totalLoss += amount - request.received;
                Entry("exit-approved", "折价退出实际到账", request.received, request.received);
            }
            else Entry("exit-refused", "退出申请未获受理");
            EnterInvestigation();
            return request;
        }

        public bool AdvanceMonth()
        {
            if (month == 7 || day != 2) return false;
            TriggerCrisis(2);
            if (PrivateOfferPending) privateOfferDecision = 3;
            var days = Days[MonthIndex];
            int amount = Ratio((principalDays + (long)principal * (days - 1)) * 8, days * 100);
            var previous = month;
            month++;
            day = 1;
            principalDays = 0;
            attempt = 0;
            cashOnly = false;
            attemptPaid = false;
            sinceLastDocument = 0;
            TriggerCrisis(0);
            if (ThisMonthCrisis)
            {
                unpaidInterest += amount;
                Entry("interest-unpaid", previous + "月应计收益暂未支付", amount);
            }
            else
            {
                totalInterest += amount;
                Entry("interest-paid", previous + "月应计收益实际到账", amount, amount);
            }
            NewBoard(out _);
            return true;
        }

        void NewBoard(out int[] order)
        {
            board = DeskBoardRules.Create(Hash(seed + "|board|" + MonthIndex + "|" + attempt), out order);
        }

        public bool Restart(bool earningOnly)
        {
            if (day != 2 || !earningOnly && !CanResumeInvestigation) return false;
            RestartCore(earningOnly, out _);
            return true;
        }

        void RestartCore(bool earningOnly, out int[] order)
        {
            attempt++;
            cashOnly = earningOnly;
            attemptPaid = false;
            sinceLastDocument = 0;
            NewBoard(out order);
        }

        public bool PerformPick(int id, bool fromReserve)
        {
            if (day != 2) return false;
            int before = board.investigationMatches;
            bool changed = fromReserve ? DeskBoardRules.Recall(board, id) : DeskBoardRules.Pick(board, id);
            if (!changed) return false;
            AfterPick(before);
            return true;
        }

        public bool PerformTool(DeskBoardTool tool) => day == 2 && DeskBoardRules.Use(board, tool);

        public bool FastClear()
        {
            if (day != 2 || board.status == DeskBoardStatus.Cleared) return false;
            RestartCore(cashOnly, out int[] order);
            foreach (int id in order)
            {
                int before = board.investigationMatches;
                if (!DeskBoardRules.Pick(board, id)) throw new InvalidOperationException("The generated board solution is invalid.");
                AfterPick(before);
            }
            return board.status == DeskBoardStatus.Cleared;
        }

        void AfterPick(int before)
        {
            if (!cashOnly && board.investigationMatches > before && delivered.Count < DocumentCap)
            {
                sinceLastDocument++;
                if (sinceLastDocument == 3)
                {
                    sinceLastDocument = 0;
                    for (var i = 0; i <= MonthIndex; i++)
                    {
                        var next = Shuffle(Documents[i], seed + "|blind|" + i).FirstOrDefault(id => !delivered.Contains(id));
                        if (next == null) continue;
                        delivered.Add(next);
                        break;
                    }
                    if (Documents[MonthIndex].All(delivered.Contains)) TriggerCrisis(2);
                }
            }
            if (board.status == DeskBoardStatus.Failed) sinceLastDocument = 0;
            if (board.status != DeskBoardStatus.Cleared || attemptPaid || !cashOnly && boardPaid[MonthIndex]) return;
            if (!cashOnly) boardPaid[MonthIndex] = true;
            attemptPaid = true;
            earnedTiles += ClearReward;
            Entry(cashOnly ? "board-replay-reward" : "board-reward",
                cashOnly ? "重开牌局清盘奖金" : "当月首次清盘奖金", ClearReward, ClearReward);
        }
    }
}


