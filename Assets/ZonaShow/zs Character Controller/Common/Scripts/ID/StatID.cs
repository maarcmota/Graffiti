namespace ZsCharacterController
{
    [System.Serializable]
    [UnityEngine.CreateAssetMenu(menuName = "ZsCharacterController/ID/Stat", fileName = "New Stat ID", order = -1000)]
    public class StatID : IDs
    {
        #region CalculateID
#if UNITY_EDITOR
        private void Reset() => GetID();

        [UnityEngine.ContextMenu("Get ID")]
        public void GetID() => FindID<StatID>();
#endif
        #endregion
    }
}

