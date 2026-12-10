// Deep Space 8K Unity Starter Kit — Examples
// Keeps a GameObject on its participant's floor position. Small helper used by the examples.

using UnityEngine;

namespace DeepSpaceKit.Examples
{
    /// <summary>Keeps a GameObject on its participant's floor position (example helper).</summary>
    public class FollowParticipant : MonoBehaviour
    {
        Participant participant;
        float height;

        public void Init(Participant p, float heightMeters)
        {
            participant = p;
            height = heightMeters;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (participant == null) return;
            transform.position = participant.WorldPosition + Vector3.up * height;
        }
    }
}
