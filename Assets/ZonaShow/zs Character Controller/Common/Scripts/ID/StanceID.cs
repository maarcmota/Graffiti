namespace ZsCharacterController
{
    [System.Serializable]
    [UnityEngine.CreateAssetMenu(menuName = "ZsCharacterController/ID/Stance", fileName = "New Stance ID", order = -1000)]
    public class StanceID : IDs 
    {
        #region CalculateID
#if UNITY_EDITOR
        private void Reset() => GetID();

        [UnityEngine.ContextMenu("Get ID")]
        public void GetID() => FindID<StanceID>();
#endif
        #endregion
    }
}
