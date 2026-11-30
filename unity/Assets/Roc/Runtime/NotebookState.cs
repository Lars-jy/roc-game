using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Roc
{
    [Serializable]
    internal sealed class NotebookAnswer
    {
        public string id;
        public List<string> links = new List<string>();
        public int yesNo = -1;
        public List<NotebookNumber> numbers = new List<NotebookNumber>();

        public string Number(string field)
        {
            var entry = numbers.Find(item => item.id == field);
            return entry == null ? "" : entry.value;
        }
    }

    [Serializable]
    internal sealed class NotebookNumber
    {
        public string id;
        public string value;
    }

    [Serializable]
    internal sealed class NotebookPosition
    {
        public string id;
        public Vector2 position;
    }

    [Serializable]
    internal sealed class NotebookState
    {
        public List<NotebookAnswer> answers = new List<NotebookAnswer>();
        public List<string> read = new List<string>();
        public List<string> placed = new List<string>();
        public List<string> removed = new List<string>();
        public List<string> baseline = new List<string>();
        public List<NotebookPosition> positions = new List<NotebookPosition>();
        public int baselineMonth = -1;
        public bool skipped;

        public NotebookAnswer Find(string id) => answers.Find(answer => answer.id == id);

        public NotebookAnswer Get(string id)
        {
            var answer = Find(id);
            if (answer != null) return answer;
            answer = new NotebookAnswer { id = id };
            answers.Add(answer);
            return answer;
        }

        public void PutPosition(string id, Vector2 position)
        {
            var entry = positions.Find(item => item.id == id);
            if (entry == null)
            {
                entry = new NotebookPosition { id = id };
                positions.Add(entry);
            }
            entry.position = position;
        }

        public IEnumerable<string> Edges()
        {
            return answers.SelectMany(answer => answer.links.Select(card => answer.id + "|" + card));
        }

        public static NotebookState Restore(RocGame game)
        {
            var raw = game.State.investigationData;
            if (!string.IsNullOrEmpty(raw))
            {
                try { return JsonUtility.FromJson<NotebookState>(raw) ?? new NotebookState(); }
                catch (ArgumentException) { }
            }
            return new NotebookState();
        }

        public void Save(RocGame game)
        {
            game.State.investigationData = JsonUtility.ToJson(this);
            game.Persist();
        }
    }

    internal sealed class NotebookRules
    {
        static readonly Regex Amount = new Regex(@"^(?:\d+|\d{1,3}(?:,\d{3})+)(?:\.\d{1,2})?$");
        readonly RocGame game;
        readonly NotebookState state;
        readonly Dictionary<string, NotebookCardData> definitions;
        readonly Dictionary<string, (NotebookCardData card, NotebookQuestionData question)> questions;

        public NotebookRules(RocGame game, NotebookCatalogAsset catalog, NotebookState state)
        {
            this.game = game;
            this.state = state;
            definitions = catalog.cards.ToDictionary(card => card.id);
            questions = catalog.cards.SelectMany(card => card.questions.Select(question => (card, question)))
                .ToDictionary(pair => pair.question.id);
        }

        bool Talk(string id) => game.State.talks.Contains(id);
        bool Read(params string[] ids) => ids.Any(state.read.Contains);

        public bool Visible(string id) => Visible(id, new HashSet<string>());

        bool Visible(string id, HashSet<string> visiting)
        {
            if (!definitions.TryGetValue(id, out var card)) return false;
            if (id == "invitation" || id == "zhou" || id == "lu" || id == "project" || id == "company") return true;
            if (state.skipped) return true;
            if (game.HasCard(id) && card.type != "conclusion") return true;
            if (card.type == "conclusion") return card.unlockQuestions.All(question => Evaluate(question, visiting));
            switch (id)
            {
                case "lin": return Talk("T06");
                case "accounts": return game.State.month >= 6 && Read("D06", "D07", "D08", "D13");
                case "payouts": return game.State.month >= 7 && Read("D10", "D11");
                case "crisis": return Read("D12B");
                case "C": return Read("D06", "D07");
                case "M": return Read("D06", "D08", "D13");
                case "zhou-income": return Talk("T01");
                case "zhou-principal": return Talk("T02");
                case "zhou-knowledge": return Talk("T03");
                case "lu-pitch": return Talk("T04");
                case "lin-role": return Talk("T06");
                case "private-invitation": return Talk("T19");
                default: return false;
            }
        }

        public bool Correct(string id) => Evaluate(id, new HashSet<string>());

        bool Evaluate(string id, HashSet<string> visiting)
        {
            if (!questions.TryGetValue(id, out var item) || !visiting.Add(id)) return false;
            var answer = state.Find(id);
            var result = answer != null && Visible(item.card.id, visiting) && answer.links.Count > 0 &&
                answer.links.Count <= item.question.maximum &&
                answer.links.All(card => item.question.allowed.Contains(card) && Visible(card, visiting)) &&
                InputMatches(item.question, answer);
            visiting.Remove(id);
            return result;
        }

        public bool Answered(string id)
        {
            if (!questions.TryGetValue(id, out var item) || !Visible(item.card.id)) return false;
            var answer = state.Find(id);
            if (answer == null || !answer.links.Any(Visible)) return false;
            if (item.question.type == "boolean") return answer.yesNo >= 0;
            if (item.question.type == "number") return item.question.fields.All(field => TryAmount(answer.Number(field.id), out _));
            return true;
        }

        static bool InputMatches(NotebookQuestionData question, NotebookAnswer answer)
        {
            if (question.type == "boolean") return answer.yesNo == (question.expected ? 1 : 0);
            if (question.type == "number") return question.fields.All(field =>
                TryAmount(answer.Number(field.id), out var value) && value == field.expected);
            return true;
        }

        static bool TryAmount(string raw, out decimal value)
        {
            value = 0;
            raw = raw.Trim();
            return Amount.IsMatch(raw) &&
                decimal.TryParse(raw.Replace(",", ""), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) &&
                value <= 1000000000000m;
        }
    }
}

