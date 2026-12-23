using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>The form for what a buyer gives or gets back.</summary>
public sealed class OrderReturnInput
{
    public OrderReturnReason? Reason { get; set; }

    public string? Note { get; set; }

    public IReadOnlyList<OrderReturnLineInput> Lines { get; set; } = [];

    /// <summary>Besides the goods, such as the shipping.</summary>
    public string? OtherToman { get; set; }

    /// <summary>Of the transfer, when the money went back already.</summary>
    public string? RefundReference { get; set; }
}
