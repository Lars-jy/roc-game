using UnityEngine;

namespace Roc
{
    public abstract class RocPage : MonoBehaviour
    {
        RocGame game;
        protected RocGame Game => game ? game : (game = GetComponentInParent<RocGame>(true));
        public virtual void Shown() { }
        public virtual void Hidden() { }
    }
}

