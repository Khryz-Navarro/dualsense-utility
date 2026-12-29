namespace DualSenseUtility.Tests;

[TestClass]
public class BatteryAlertTests
{
    readonly BatteryAlert alert = new();

    [TestMethod]
    public void Warns_once_at_the_second_low_reading_in_a_row()
    {
        Assert.IsFalse(Discharging(25));
        Assert.IsFalse(Discharging(15));
        Assert.IsTrue(Discharging(15));
        Assert.IsFalse(Discharging(15));
        Assert.IsFalse(Discharging(5));
    }

    [TestMethod]
    public void One_odd_low_reading_is_not_enough()
    {
        Assert.IsFalse(Discharging(5));
        Assert.IsFalse(Discharging(65));
        Assert.IsFalse(Discharging(5));
    }

    [TestMethod, DataRow(PowerState.Charging), DataRow(PowerState.Full)]
    public void Warns_again_after_charging(PowerState charged)
    {
        WarnOnce();
        Assert.IsFalse(alert.Update(15, charged));
        Assert.IsFalse(Discharging(15));
        Assert.IsTrue(Discharging(15));
    }

    [TestMethod]
    public void Warns_again_after_charging_while_it_was_switched_off()
    {
        WarnOnce();
        Assert.IsFalse(Discharging(95));
        Assert.IsFalse(Discharging(95));
        WarnOnce();
    }

    [TestMethod, DataRow(95, PowerState.Discharging), DataRow(0, PowerState.Error)]
    public void Does_not_warn_again_after_reconnecting_with_an_odd_reading(int percent, PowerState power)
    {
        WarnOnce();
        Assert.IsFalse(alert.Update(percent, power));
        Assert.IsFalse(Discharging(15));
        Assert.IsFalse(Discharging(15));
    }

    [TestMethod, DataRow(PowerState.Charging), DataRow(PowerState.Full), DataRow(PowerState.Error)]
    public void Only_a_discharging_battery_can_be_low(PowerState power)
    {
        Assert.IsFalse(alert.Update(5, power));
        Assert.IsFalse(alert.Update(5, power));
    }

    bool Discharging(int percent) => alert.Update(percent, PowerState.Discharging);

    void WarnOnce()
    {
        Discharging(15);
        Assert.IsTrue(Discharging(15));
    }
}
