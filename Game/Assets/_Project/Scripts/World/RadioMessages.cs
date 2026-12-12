using System.Collections;
using UnityEngine;
using Veilstrike.UI;

namespace Veilstrike.World
{
    /// <summary>Scene-specific HQ radio lines (hints, where the supplies are), played through the radio box
    /// after the mission intro and HQ's opening words.</summary>
    public class RadioMessages : MonoBehaviour
    {
        [System.Serializable]
        public struct Line
        {
            public float delay;
            [TextArea] public string text;
            public float seconds;
        }

        public Line[] lines =
        {
            new Line { delay = 2f, text = "HQ: Agent, the outpost is 50 metres north. Stay out of sight.", seconds = 5f },
        };

        IEnumerator Start()
        {
            while (!Broadcast.Instance || !Broadcast.Ready) yield return null;
            foreach (var l in lines)
            {
                yield return new WaitForSeconds(l.delay);
                Broadcast.Say(l.text);
            }
        }
    }
}
