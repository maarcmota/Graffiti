namespace ZsCharacterController
{
    [System.Serializable]
    [UnityEngine.CreateAssetMenu(menuName = "ZsCharacterController/ID/State", fileName = "New State ID", order = -1000)]
    public class StateID : IDs 
    {
        #region CalculateID
#if UNITY_EDITOR
        private void Reset() => GetID();

        [UnityEngine.ContextMenu("Get ID")]
        public void GetID() => FindID<StateID>();
#endif
        #endregion
    }
}