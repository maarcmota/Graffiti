using UnityEngine;

namespace ZsCharacterController
{
    [AddComponentMenu("ZsCharacterController/Utilities/Ragdoll/Limb")] 
    public class Limb : MonoBehaviour
    {
        [Tooltip("The bones has to be on the same order than the Attached bones on the Dismember Script")]
        public Transform[] Bones;
    }
}
