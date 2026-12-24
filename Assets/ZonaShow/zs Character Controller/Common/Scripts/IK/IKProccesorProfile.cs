using UnityEngine;

#if UNITY_EDITOR
#endif


namespace ZsCharacterController.IK
{
    [CreateAssetMenu(menuName = "ZsCharacterController/IK/IK Processor Profile", fileName = "New IK Profile")]
    public class IKProcessorProfile : ScriptableObject
    {
        public IKSet set;
    }
}
