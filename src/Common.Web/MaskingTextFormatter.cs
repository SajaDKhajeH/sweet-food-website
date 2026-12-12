using System.Globalization;
using Orak.SharedKernel.Text;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Compact;

namespace Orak.Web.Common;

/// <summary>JSON log lines with mobile numbers masked wherever they occur, exception text included.</summary>
internal sealed class MaskingTextFormatter : ITextFormatter
{
    private readonly CompactJsonFormatter _inner = new();

    public void Format(LogEvent logEvent, TextWriter output)
    {
        using var buffer = new StringWriter(CultureInfo.InvariantCulture);
        _inner.Format(logEvent, buffer);
        output.Write(LogRedaction.MaskMobiles(buffer.ToString()));
    }
}
