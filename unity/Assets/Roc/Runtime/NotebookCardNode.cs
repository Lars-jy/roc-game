using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed class NotebookCardNode : MonoBehaviour
    {
        public string id;
        public RectTransform port;
        public Button read;
        public Button remove;
        public Image stampImage;
        public RectTransform Root => (RectTransform)transform;
    }
}
