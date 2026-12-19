using CozyKit;

namespace SkyDrift;

/// The pointer playing with the snow: a quick pointer parts the falling flakes, passing through the snow
/// on a window top knocks it off, a quick sweep kicks up the drift, and a pointer resting in the drift
/// melts a little dip. The pointer part of the Mac's ExtrasSystem (`stepPointer` and `cursorUniform`),
/// kept separate here until the rest of the extras arrive.
internal sealed class PointerPlay
{
    readonly SettledSnow settled;
    public bool cursorPlay = true;
    public bool snowing = true;

    Double2 pointer;
    double pointerSpeed;
    Double2 pointerVelocity;
    float pushStrength;
    double lastStep = -1;
    double restingSince;
    double lastMelt;

    public PointerPlay(SettledSnow settled) => this.settled = settled;

    public void Step(double now)
    {
        var dt = now - lastStep;
        if (lastStep < 0 || dt > 0.5) { lastStep = now; pointer = Pointer.location; return; }
        if (dt < 0.004) return;
        lastStep = now;

        var current = Pointer.location;
        var previous = pointer;
        var moved = current - pointer;
        var instant = Math.Sqrt(moved.x * moved.x + moved.y * moved.y) / dt;
        pointerSpeed = pointerSpeed * 0.5 + instant * 0.5;
        pointerVelocity = pointerVelocity * 0.5 + moved / dt * 0.5;
        pointer = current;
        if (!cursorPlay)
        {
            pushStrength = 0;
            return;
        }
        var target = snowing ? CursorPush.strength(pointerSpeed) : 0;
        pushStrength = Math.Max(target, pushStrength - (float)dt * 2.2f);

        // Passing through settled snow knocks it off a window top, and a quick sweep kicks up the drift.
        // Not while a button is down (dragging a window or a snowball, selecting), nor with Alt or Shift.
        // A jump of more than a screen's width is the pointer arriving from elsewhere, not a sweep.
        if (!Pointer.primaryDown && !Pointer.option && !Pointer.shift && moved != Double2.zero &&
            Math.Abs(moved.x) < 1500 && Math.Abs(moved.y) < 1500)
        {
            var fast = pointerSpeed > PointerBrush.kickSpeed;
            settled.brush(previous, current, pointerVelocity, fast);
        }

        // A pointer resting in the drift melts a little dip under it.
        if (pointerSpeed > 25) restingSince = now;
        if (!(now - restingSince > 1.2 && now - lastMelt > 0.2)) return;
        if (settled.groundHeight(current.x) is not double depth || !(depth > 2)) return;
        if (settled.groundY(current.x) is not double ground || !(current.y < ground + depth + 4) || current.y < ground - 2) return;
        var meltDt = Math.Min(now - lastMelt, 0.5);
        lastMelt = now;
        settled.meltGround(current.x, 16, (float)(3.5 * meltDt));
    }

    /// The pointer for the flake shader on one screen: x, y (screen-local), radius, strength.
    public Float4 cursorUniform(Rect screen)
    {
        if (!cursorPlay || !(pushStrength > 0)) return Float4.zero;
        return new Float4((float)(pointer.x - screen.minX), (float)(pointer.y - screen.minY), 80, pushStrength);
    }
}
