// ============================================================================
// İZ · PlacedTrap.cs
// Mekanik: İlk prototip: odaya yerleştirilen tek bir tuzak.
// Neden:   Eski sürümün parçası; İZ'de yerini IZTrapField aldı.
// ============================================================================

using UnityEngine;

public sealed class PlacedTrap : MonoBehaviour
{
    [SerializeField] Renderer[] visuals;
    [SerializeField] Collider trigger;
    TrapEscapeGame game;
    bool spent;

    public void Initialize(TrapEscapeGame owner, bool visible)
    {
        game = owner;
        if (visuals == null || visuals.Length == 0) visuals = GetComponentsInChildren<Renderer>(true);
        if (trigger == null) trigger = GetComponent<Collider>();
        SetVisible(visible);
    }

    public void SetVisible(bool visible)
    {
        if (visuals == null) return;
        foreach (Renderer item in visuals) if (item != null) item.enabled = visible;
    }

    public void Disarm()
    {
        spent = true;
        if (trigger != null) trigger.enabled = false;
        SetVisible(true);
    }

    void OnTriggerEnter(Collider other)
    {
        if (spent || game == null || game.CurrentPhase != TrapEscapeGame.Phase.Running) return;
        TrapRunnerController runner = other.GetComponentInParent<TrapRunnerController>();
        if (runner == null) return;
        SetVisible(true);
        game.TriggerTrap(this);
    }
}
