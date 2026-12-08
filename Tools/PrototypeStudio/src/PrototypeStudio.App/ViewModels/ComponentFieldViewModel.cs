using PrototypeStudio.Core.Prototypes;

namespace PrototypeStudio.App.ViewModels;

public sealed class ComponentFieldViewModel : ObservableObject
{
    private string _value;

    public ComponentFieldViewModel(ComponentFieldDefinition definition, string? value)
    {
        Definition = definition;
        OriginalValue = value ?? string.Empty;
        _value = OriginalValue;
    }

    public ComponentFieldDefinition Definition { get; }
    public string ComponentType => Definition.ComponentType;
    public string Field => Definition.Field;
    public string Label => $"{Definition.ComponentType}.{Definition.Field}";
    public string Hint => Definition.Hint ?? string.Empty;
    public string OriginalValue { get; }

    public string Value
    {
        get => _value;
        set
        {
            if (SetProperty(ref _value, value))
                OnPropertyChanged(nameof(IsDirty));
        }
    }

    public bool IsDirty => !string.Equals(Value, OriginalValue, StringComparison.Ordinal);
}
