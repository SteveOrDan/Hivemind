public enum ModifierType
{
    Flat,
    Percentage
}

public class Stat
{
    private readonly float _baseValue;

    private float _flatModifier;

    private float _percentageModifier;

    public Stat(float baseValue)
    {
        _baseValue = baseValue;
        UpdateValue();
    }

    public float FinalValue { get; private set; }

    public void UpdateValue()
    {
        FinalValue = _baseValue * (1 + _percentageModifier) + _flatModifier;
    }

    public void AddModifier(float value, ModifierType type)
    {
        switch (type)
        {
            case ModifierType.Flat:
                _flatModifier += value;
                break;
            case ModifierType.Percentage:
                _percentageModifier += value;
                break;
        }

        UpdateValue();
    }

    public void RemoveModifier(float value, ModifierType type)
    {
        AddModifier(-value, type);
    }
}