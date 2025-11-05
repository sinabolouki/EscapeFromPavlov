using UnityEngine;
using UnityEngine.Serialization;

public class PlayerContainer : MonoBehaviour
{
    // character container to control animations
    [FormerlySerializedAs("characterContainer")] [SerializeField] private AnimationController animationController;

        private void Start()
        {
            
        }
        
        public void Update()
        {
            //TODO: check for player inputs and move character accordingly, call characterContainer to set animations
            
        }
    
}
