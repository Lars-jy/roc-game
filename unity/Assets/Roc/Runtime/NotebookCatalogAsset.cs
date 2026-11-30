using System;
using System.Linq;
using UnityEngine;

namespace Roc
{
    [Serializable]
    public sealed class NotebookFieldData
    {
        public string id;
        public string label;
        public string unit;
        public int expected;
    }

    [Serializable]
    public sealed class NotebookQuestionData
    {
        public string id;
        public string prompt;
        public string type;
        public string hint;
        public string result;
        public string[] allowed;
        public int maximum;
        public bool expected;
        public NotebookFieldData[] fields;
    }

    [Serializable]
    public sealed class NotebookTableRow
    {
        public string[] cells;
    }

    [Serializable]
    public sealed class NotebookSectionData
    {
        public string kind;
        public string title;
        [TextArea(2, 8)] public string text;
        public string[] heading;
        public NotebookTableRow[] rows;
    }

    [Serializable]
    public sealed class NotebookDocumentData
    {
        public string title;
        public string issuer;
        public string date;
        public string number;
        public NotebookSectionData[] sections;
    }

    [Serializable]
    public sealed class NotebookCardData
    {
        public string id;
        public string title;
        public string subtitle;
        public string type;
        public string category;
        public string art;
        public string[] unlockQuestions;
        public NotebookQuestionData[] questions;
        public NotebookDocumentData record;

        public bool IsTask => type == "task";
    }

    [Serializable]
    public sealed class NotebookReportField
    {
        public string id;
        [TextArea(2, 5)] public string label;
    }

    [CreateAssetMenu(menuName = "R.O.C/调查资料目录")]
    public sealed class NotebookCatalogAsset : ScriptableObject
    {
        const string ResourcePath = "Roc/Data/NotebookCatalog";
        public NotebookCardData[] cards = Array.Empty<NotebookCardData>();
        public NotebookReportField[] reportFields = Array.Empty<NotebookReportField>();

        [Serializable]
        sealed class Data
        {
            public NotebookCardData[] cards;
            public NotebookReportField[] reportFields;
        }

        internal static NotebookCatalogAsset Load()
        {
            var asset = Resources.Load<NotebookCatalogAsset>(ResourcePath);
            if (asset != null) return asset;
            var file = Resources.Load<TextAsset>("Roc/Data/Investigation");
            if (file == null) throw new InvalidOperationException("Missing native investigation catalog.");
            var data = JsonUtility.FromJson<Data>(file.text);
            var generated = CreateInstance<NotebookCatalogAsset>();
            generated.cards = data.cards;
            generated.reportFields = data.reportFields;
            if (generated.cards.Sum(card => card.questions.Length) != 28 || generated.reportFields.Length != 4)
                throw new InvalidOperationException("The investigation catalog must retain the original 28 questions and 4 report prompts.");
            return generated;
        }

#if UNITY_EDITOR
        internal static NotebookCatalogAsset LoadForEditing()
        {
            var asset = Load();
            if (!UnityEditor.EditorUtility.IsPersistent(asset))
                UnityEditor.AssetDatabase.CreateAsset(asset, "Assets/Resources/" + ResourcePath + ".asset");
            return asset;
        }
#endif
    }
}

