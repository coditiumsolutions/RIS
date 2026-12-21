using ResidentPortal.Models;
using ResidentPortal.Services;

namespace ResidentPortal.Tests;

public class RentManagementServiceTests
{
    [Fact]
    public void Allocate_applies_partial_payment_to_oldest_balances_first()
    {
        var allocations = RentManagementService.Allocate(
        [
            (1, 1000m),
            (2, 500m)
        ], 1200m);

        Assert.Equal(2, allocations.Count);
        Assert.Equal(new RentAllocation(1, 1000m), allocations[0]);
        Assert.Equal(new RentAllocation(2, 200m), allocations[1]);
    }

    [Fact]
    public void ChargeStatus_marks_partial_and_paid()
    {
        Assert.Equal(RentChargeStatuses.Unpaid, RentManagementService.ChargeStatus(1000m, 0m));
        Assert.Equal(RentChargeStatuses.Partial, RentManagementService.ChargeStatus(1000m, 250m));
        Assert.Equal(RentChargeStatuses.Paid, RentManagementService.ChargeStatus(1000m, 1000m));
    }
}
