using UnityEngine;

public class OCRAHazardVolume : MonoBehaviour
{
    [TextArea] public string hazard = "Conveyor nip / pinch point";
    public string eventCode = "PINCH_ZONE_ENTRY";
    int entryCount;

    void OnTriggerEnter(Collider other)
    {
        if (other.transform.root.CompareTag("Player"))
        {
            entryCount++;
            Debug.LogWarning("[OCRA SAFETY EVENT] " + eventCode + " | " + hazard +
                " | Entries: " + entryCount, this);
        }
    }

    public int EntryCount { get { return entryCount; } }
}
