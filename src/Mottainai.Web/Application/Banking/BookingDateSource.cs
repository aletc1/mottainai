namespace Mottainai.Web.Application.Banking;

/// <summary>Which date of the bank's transaction became the booking date (the database column is NOT NULL, so a bank that omits it needs a fallback).</summary>
public enum BookingDateSource
{
    Booking,
    Value,
    Transaction,
}
