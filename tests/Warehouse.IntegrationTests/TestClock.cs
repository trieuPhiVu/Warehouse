namespace Warehouse.IntegrationTests;

// A clock the test can set. A small TimeProvider subclass, so no extra package is needed.
// Until SetUtcNow is called it follows the real time, so older tests that compare with
// the real clock keep working.
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset? _fixed;

    public override DateTimeOffset GetUtcNow() => _fixed ?? base.GetUtcNow();

    public void SetUtcNow(DateTimeOffset now) => _fixed = now;
}
