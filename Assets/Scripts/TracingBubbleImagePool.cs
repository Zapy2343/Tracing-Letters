using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Tracing Letters/Bubble Image Pool")]
public class TracingBubbleImagePool : ScriptableObject
{
    [SerializeField] private TracingSet tracingSet = TracingSet.KaKha;
    [Tooltip("Possible distractors for this set. The current character's correct image is excluded.")]
    [SerializeField] private List<Sprite> bubbleOptionImages = new List<Sprite>();

    public TracingSet Set => tracingSet;
    public IReadOnlyList<Sprite> Images => bubbleOptionImages;
}
