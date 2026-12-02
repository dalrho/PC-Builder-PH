using PcBuilder.Core.Models;

namespace PcBuilder.Web.Services;

public sealed class BuildState
{
    private readonly Dictionary<SlotKind, string> _selectedParts = [];

    public IReadOnlyDictionary<SlotKind, string> SelectedParts => _selectedParts;
    public bool IsInitialized { get; private set; }
    public event Action? Changed;

    public void Restore(IEnumerable<KeyValuePair<string, string>> savedParts)
    {
        _selectedParts.Clear();
        foreach (var (slotName, partId) in savedParts)
        {
            if (Enum.TryParse<SlotKind>(slotName, true, out var slot) &&
                Enum.IsDefined(slot) &&
                !string.IsNullOrWhiteSpace(partId))
            {
                _selectedParts[slot] = partId;
            }
        }

        IsInitialized = true;
        Changed?.Invoke();
    }

    public void Select(SlotKind slot, string? partId)
    {
        if (!IsInitialized)
            return;

        if (string.IsNullOrWhiteSpace(partId))
            _selectedParts.Remove(slot);
        else
            _selectedParts[slot] = partId;
        Changed?.Invoke();
    }

    public void Clear()
    {
        if (!IsInitialized)
            return;
        if (_selectedParts.Count == 0)
            return;
        _selectedParts.Clear();
        Changed?.Invoke();
    }
}
