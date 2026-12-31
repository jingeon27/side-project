function createBuffer(context: AudioContext, duration: number, sample: (time: number) => number) {
  const buffer = context.createBuffer(1, Math.ceil(duration * context.sampleRate), context.sampleRate);
  const data = buffer.getChannelData(0);
  data.forEach((_, index) => {
    data[index] = sample(index / context.sampleRate);
  });
  return buffer;
}

const noise = () => Math.random() * 2 - 1;

function createBurst(context: AudioContext) {
  const burst = createBuffer(context, 2, (time) => {
    // A rapidly dropping pitch under a short pressure wave, followed by scattered sparks.
    const phase = 2 * Math.PI * (51 * time + 3 * (1 - Math.exp(-29 * time)));
    const thump = 0.25 * Math.sin(phase) * Math.exp(-8 * time);
    return Math.min(1, time * 400) * (thump + 0.15 * noise() * Math.exp(-5 * time));
  });
  const data = burst.getChannelData(0);
  for (const offset of Array.from({ length: 42 }, () => 0.12 + Math.random() ** 2 * 1.6)) {
    const start = Math.floor(offset * context.sampleRate);
    const spark = data.subarray(start, start + Math.floor(0.08 * context.sampleRate));
    spark.forEach((value, index) => {
      spark[index] = value + 0.09 * noise() * Math.exp(-offset - (80 * index) / context.sampleRate);
    });
  }
  return burst;
}

function createSession(context: AudioContext) {
  const output = context.createDynamicsCompressor();
  output.threshold.value = -12;
  output.knee.value = 6;
  output.attack.value = 0;
  output.connect(context.destination);

  const tick = createBuffer(context, 0.16, (time) => {
    const envelope = Math.min(1, time * 500) * Math.exp(-36 * time);
    return 0.12 * Math.sin(2 * Math.PI * 880 * time) * envelope;
  });
  const burst = createBurst(context);

  function play(buffer: AudioBuffer, rate: number) {
    const source = context.createBufferSource();
    source.buffer = buffer;
    source.playbackRate.value = rate;
    source.connect(output);
    source.onended = () => source.disconnect();
    source.start();
  }

  return { context, tick: () => play(tick, 1), boom: () => play(burst, 0.8 + Math.random() * 0.4) };
}

export class SoundEffects {
  private session?: ReturnType<typeof createSession>;

  async enable(): Promise<void> {
    if (this.session) return;
    const context = new AudioContext();
    try {
      this.session = createSession(context);
      await context.resume();
      if (this.session?.context === context) this.tick();
    } catch (error) {
      if (this.session?.context === context) this.session = undefined;
      if (context.state !== 'closed') void context.close();
      throw error;
    }
  }

  disable(): void {
    void this.session?.context.close();
    this.session = undefined;
  }

  tick(): void {
    this.session?.tick();
  }

  boom(): void {
    this.session?.boom();
  }
}
