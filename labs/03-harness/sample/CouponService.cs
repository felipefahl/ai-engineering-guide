public class CouponService(IReadOnlyList<Coupon> coupons)
{
    public decimal DiscountFor(decimal total, string? code)
    {
        var coupon = coupons.FirstOrDefault(c => c.Code == code);
        if (coupon is null)
            return 0;

        return total > coupon.MinimumTotal
            ? total * coupon.Percent / 100
            : 0;
    }
}

public record Coupon(string Code, decimal Percent, decimal MinimumTotal);
