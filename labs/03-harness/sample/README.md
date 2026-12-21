# Shop

A small checkout. `Checkout.cs` adds up the lines and asks `CouponService.cs` for the discount.

Coupons live in `coupons.json`:

- `percent` is the discount.
- `minimumTotal` is the smallest order that gets it. An order of exactly that amount gets the discount.
