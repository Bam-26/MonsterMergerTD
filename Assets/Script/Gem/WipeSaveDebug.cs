using UnityEngine;

public class WipeSaveDebug : MonoBehaviour
{
    [ContextMenu("WIPE SAVE FILE")]
    public void WipeSave()
    {
        if (!GameDebugConfig.IsDebugAllowed || PersistenceManager.Instance == null) return;
        PersistenceManager.Instance.ResetProgress();
    }
}
