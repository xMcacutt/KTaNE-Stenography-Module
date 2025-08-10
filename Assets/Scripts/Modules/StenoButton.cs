using UnityEngine;

namespace KModkit.Modules
{
    public enum StenoButtonType
    {
        Left,
        Vowel,
        Right,
        Star
    }
    
    public class StenoButton : MonoBehaviour
    {
        public bool Toggled;
        public string Letter;
        public StenoButtonType type;
    }
}