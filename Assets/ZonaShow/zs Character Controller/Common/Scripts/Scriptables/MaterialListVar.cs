using UnityEngine; 

namespace ZsCharacterController.Scriptables
{
    ///<summary> Store a list of Materials</summary>
    [CreateAssetMenu(menuName = "ZsCharacterController/Collections/Material Set", order = 1000)]
    public class MaterialListVar : ScriptableList<Material> {}
}