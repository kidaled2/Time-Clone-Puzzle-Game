using UnityEngine;

namespace TimeClone.UI
{
    /// <summary>Lets the menu robot and its echoes press real pressure plates.</summary>
    public sealed class MenuActor : MonoBehaviour, IActorTag
    {
        public string ActorId => name;
    }
}
