public enum ModifierType
{
    Flat,
    Percentage
}

public class Stat
{
    private readonly float _baseValue;
    
    private float _percentageModifier;
    private float _flatModifier;
        
    private float _finalValue;
    public float FinalValue => _finalValue;

    public Stat(float baseValue)
    {
        _baseValue = baseValue;
        UpdateValue();
    }
    
    public void UpdateValue()
    {
        _finalValue = _baseValue * (1 + _percentageModifier) + _flatModifier;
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