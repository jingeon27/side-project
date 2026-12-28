using System;
using System.Collections.Generic;

namespace EarthB.Core;

public enum Mode { Research, Game }
public enum Stage { Empty, Grain, Sprout, Ripe }
public enum Act { Up, Down, Left, Right, Pick, Drop, Eat, Wait }
public enum EventKind { Drop, Sprout, Mature, Pick, Eat, Rain }

public readonly struct Observation(int state, int mask)
{
    public int State { get; } = state;
    public int Mask { get; } = mask;
    public bool Wet => (State / 500 & 1) != 0;
    public bool Allows(Act action) => (Mask & (1 << (int)action)) != 0;
}

// Grain is the original ID. A maturation creates Product, Product + 1 and Product + 2, in that order.
// IDs start at 1 for grains and 0 for people. Person = -1 means an environmental change.
public readonly struct Fact(int tick, EventKind kind, int person, int cell, int grain, int product = 0)
{
    public int Tick { get; } = tick;
    public EventKind Kind { get; } = kind;
    public int Person { get; } = person;
    public int Cell { get; } = cell;
    public int Grain { get; } = grain;
    public int Product { get; } = product;
}

public readonly struct Decision(int person, int cell, int target, Observation observation, Act action,
    bool success, int satiety, int carried, float reward)
{
    public int Person { get; } = person;
    public int Cell { get; } = cell;
    public int Target { get; } = target;
    public Observation Observation { get; } = observation;
    public Act Action { get; } = action;
    public bool Success { get; } = success;
    public int Satiety { get; } = satiety;
    public int Carried { get; } = carried;
    public float Reward { get; } = reward;
}

public sealed class TickResult(int tick, Decision[] actions, IReadOnlyList<Fact> events)
{
    public int Tick { get; } = tick;
    public Decision[] Actions { get; } = actions;
    public IReadOnlyList<Fact> Events { get; } = events;
}

// A counter-based stream. Drawing a number for one person does not advance anyone else's stream.
public static class Draw
{
    public const string Version = "counter-v1";
    private static uint Mix(uint x)
    {
        unchecked
        {
            x = (x ^ (x >> 16)) * 0x7feb352d;
            x = (x ^ (x >> 15)) * 0x846ca68b;
            return x ^ (x >> 16);
        }
    }

    public static uint At(int seed, int episode, int tick, int person, int stream, int index = 0)
    {
        unchecked
        {
            var key = Mix((uint)seed ^ 0x9e3779b9);
            key = Mix(key + (uint)episode);
            key = Mix(key + (uint)tick);
            key = Mix(key + (uint)person);
            return Mix(Mix(key + (uint)stream) + (uint)index);
        }
    }
}
