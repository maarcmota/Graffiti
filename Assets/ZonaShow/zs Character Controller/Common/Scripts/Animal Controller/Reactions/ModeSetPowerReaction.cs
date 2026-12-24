using ZsCharacterController.Controller;
using ZsCharacterController.Scriptables;
using UnityEngine;

namespace ZsCharacterController.Reactions
{
    [System.Serializable]
    [AddTypeMenu("Malbers/Animal/Mode Power")]
    public class ModeSetPowerReaction : MReaction
    {
        public override string DynamicName => "Mode Reaction";

        [Tooltip("Set the Power of the Current Mode")]
        public FloatReference ModePower = new(0);

        protected override bool _TryReact(Component component)
        {
            var animal = component as MAnimal;
            animal.Mode_SetPower(ModePower);
            return true;
        }

    }
}
