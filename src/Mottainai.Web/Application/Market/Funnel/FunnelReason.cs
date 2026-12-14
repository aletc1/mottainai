namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>Why a company stopped at a stage: it lacks a figure the rule needs (<c>Data</c>) or it has the figures and fails the rule (<c>Filter</c>).</summary>
public enum FunnelReason
{
    Data,
    Filter,
}
