using System.Collections;
using UnityEngine;
using Veilstrike.UI;

namespace Veilstrike.World
{
    /// <summary>HQ radio lines shown on the HUD at mission start (briefing hints, where to find supplies).</summary>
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
            foreach (var l in lines)
            {
                yield return new WaitForSeconds(l.delay);
                HUD.ShowMessage(l.text, l.seconds > 0 ? l.seconds : 5f);
            }
        }
    }
}
