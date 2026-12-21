namespace FlyZone.Core.Text
{
    /// <summary>Flight limits the pilot is approaching or has crossed.</summary>
    public interface IFlightAreaWarning
    {
        bool NearEdge { get; }
        bool NearCeiling { get; }
    }
}
