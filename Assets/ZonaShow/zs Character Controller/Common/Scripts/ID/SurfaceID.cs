namespace ZsCharacterController
{
    [System.Serializable]
    [UnityEngine.CreateAssetMenu(menuName = "ZsCharacterController/ID/Surface", fileName = "New Surface ID", order = -1000)]
    public class SurfaceID : IDs
    {
        #region CalculateID
#if UNITY_EDITOR
        private void Reset() => GetID();

        [UnityEngine.ContextMenu("Get ID")]
        public void GetID() => FindID<SurfaceID>();
#endif
        #endregion
    }
}

