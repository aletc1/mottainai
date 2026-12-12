using System.Text.Json;
using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>
/// A dry run of a new rule (<paramref name="Id"/> null) or of an edit of an existing one, over the whole history: it never writes. A draft that does not parse comes back with its errors
/// (a JSON location and a code each) and no numbers. A disabled draft shows what would be reverted.
/// </summary>
public sealed record PreviewRule(Guid? Id, string Name, int Priority, bool Enabled, JsonElement Conditions, JsonElement Actions, ChangeOrigin Origin) : IRequest<PreviewRule, ValueTask<Result<RulePreviewDto>>>;
