using CozyKit;

namespace SkyDrift;

/// The parts of Core Animation's `CAEmitterCell` the Mac screen saver uses: one kind of particle, with
/// the same properties and meanings (points and seconds, y up, angles in radians). A `±range` property
/// varies each particle uniformly by up to that much either way.
internal sealed class SaverEmitterCell
{
    public Texture? contents;
    /// Particles born a second (times the layer's birth rate).
    public double birthRate;
    public double velocity, velocityRange;
    /// Direction of travel; -π/2 is straight down.
    public double emissionLongitude;
    /// The width of the cone of directions around `emissionLongitude`.
    public double emissionRange;
    public double xAcceleration, yAcceleration;
    public double lifetime, lifetimeRange;
    /// Of the picture's pixel size, in points (as a cell's contents with contentsScale 1).
    public double scale = 1, scaleRange;
    /// Radians a second.
    public double spin, spinRange;
    /// Tint and opacity.
    public Float4 color = new(1, 1, 1, 1);
    public double alphaRange;
    /// Opacity change a second.
    public double alphaSpeed;
}

/// The parts of `CAEmitterLayer` the screen saver uses: a line (falling things, born along a line above
/// the top) or a rectangle (fireflies, born anywhere in it). Particles move on the CPU, which is only
/// position = start + v·t + a·t²/2 for a few dozen petals or leaves, and are drawn as sprites on the GPU.
internal sealed class SaverEmitterLayer
{
    public enum Shape { line, rectangle }

    public Shape emitterShape = Shape.line;
    public Double2 emitterPosition;
    public Double2 emitterSize;
    public List<SaverEmitterCell> emitterCells = new();
    /// 1 while running, 0 paused (no new particles; the ones alive finish their fall).
    public double birthRate = 1;

    struct Particle
    {
        public SaverEmitterCell cell;
        public Double2 start, velocity;
        public double born, lifetime, scale, spin, alpha;
    }

    readonly List<Particle> particles = new();
    double[] owed = Array.Empty<double>();
    double lastStep;
    readonly Random random = new();

    /// Starts afresh as if it had been emitting since `beginTime` (the Mac sets `beginTime` in the past
    /// so the screen is already full).
    public void restart(double beginTime)
    {
        particles.Clear();
        owed = new double[emitterCells.Count];
        lastStep = beginTime;
    }

    double vary(double value, double range) => value + range * (random.NextDouble() * 2 - 1);

    /// Births up to `now` and the end of particles whose time is up.
    public void step(double now)
    {
        if (owed.Length != emitterCells.Count) restart(now);
        var dt = now - lastStep;
        if (dt <= 0) return;
        for (int c = 0; c < emitterCells.Count; c++)
        {
            var cell = emitterCells[c];
            var rate = cell.birthRate * birthRate;
            if (rate <= 0) continue;
            owed[c] += rate * dt;
            var count = (int)Math.Floor(owed[c]);
            owed[c] -= count;
            for (int i = 0; i < count; i++)
            {
                // Spread over the interval, so a catch-up (or the first step) is not one burst.
                var born = lastStep + dt * (i + random.NextDouble()) / count;
                spawn(cell, born, now);
            }
        }
        lastStep = now;
        particles.RemoveAll(p => now - p.born > p.lifetime);
    }

    void spawn(SaverEmitterCell cell, double born, double now)
    {
        var lifetime = Math.Max(0, vary(cell.lifetime, cell.lifetimeRange));
        if (now - born > lifetime) return;
        Double2 start;
        if (emitterShape == Shape.rectangle)
            start = new Double2(emitterPosition.x + (random.NextDouble() - 0.5) * emitterSize.x,
                                emitterPosition.y + (random.NextDouble() - 0.5) * emitterSize.y);
        else
            start = new Double2(emitterPosition.x + (random.NextDouble() - 0.5) * emitterSize.x, emitterPosition.y);
        var angle = cell.emissionLongitude + (random.NextDouble() - 0.5) * cell.emissionRange;
        var speed = vary(cell.velocity, cell.velocityRange);
        particles.Add(new Particle
        {
            cell = cell,
            start = start,
            velocity = new Double2(Math.Cos(angle) * speed, Math.Sin(angle) * speed),
            born = born,
            lifetime = lifetime,
            scale = Math.Max(0, vary(cell.scale, cell.scaleRange)),
            spin = vary(cell.spin, cell.spinRange),
            alpha = vary(cell.color.w, cell.alphaRange),
        });
    }

    /// Draws the particles cell by cell, so each picture is one draw call (the Mac's layers are
    /// `.unordered` too).
    public void appendSprites(SpriteBatch into, double now)
    {
        foreach (var cell in emitterCells)
        foreach (var p in particles)
        {
            if (!ReferenceEquals(p.cell, cell) || cell.contents is not { } texture) continue;
            var age = now - p.born;
            if (age < 0) continue;
            var alpha = Math.Clamp(p.alpha + p.cell.alphaSpeed * age, 0, 1);
            if (alpha <= 0 || p.scale <= 0) continue;
            var x = p.start.x + p.velocity.x * age + 0.5 * p.cell.xAcceleration * age * age;
            var y = p.start.y + p.velocity.y * age + 0.5 * p.cell.yAcceleration * age * age;
            var size = new Float2((float)(texture.width * p.scale), (float)(texture.height * p.scale));
            var c = p.cell.color;
            into.add(new SpriteInstance(new Float2((float)x, (float)y), size, SpriteInstance.Mode.texture,
                                        color: new Float4(c.x, c.y, c.z, (float)alpha),
                                        rotation: (float)(p.spin * age)), texture);
        }
    }
}
