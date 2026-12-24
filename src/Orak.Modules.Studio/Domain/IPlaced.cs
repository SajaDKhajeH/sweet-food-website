namespace Orak.Modules.Studio.Domain;

/// <summary>A thing of a list whose order the staff decides.</summary>
internal interface IPlaced
{
    Guid Id { get; }

    /// <summary>For the audit log.</summary>
    string Label { get; }

    int SortOrder { get; }

    void PlaceAt(int sortOrder);
}
