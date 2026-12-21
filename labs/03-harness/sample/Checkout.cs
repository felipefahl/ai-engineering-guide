public class Checkout(CouponService coupons)
{
    public decimal Total(IEnumerable<OrderLine> lines, string? couponCode)
    {
        decimal total = lines.Sum(l => l.Price * l.Quantity);
        return total - coupons.DiscountFor(total, couponCode);
    }
}

public record OrderLine(string Sku, decimal Price, int Quantity);
