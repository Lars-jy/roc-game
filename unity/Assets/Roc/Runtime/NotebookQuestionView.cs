using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed class NotebookQuestionView : MonoBehaviour
    {
        public string id;
        public RectTransform port;
        public Image portImage;
        public GameObject bullet;
        public Text checkMark;
        public Text promptText;
        public GameObject chipBox;
        public Text connections;
        public Button disconnect;
        public Button yes;
        public Button no;
        public InputField[] numbers;
    }
}
