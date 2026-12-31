using System;
using System.Collections.Generic;
using System.IO;
using EarthB.Presentation;
using EarthB.Session;

namespace EarthB.Game
{
    public static class Parity
    {
        public static IEnumerable<string> Run()
        {
            var history = new GameSession(Scenario.PreparedSeed).Original;
            for (var i = 1; i <= Scenario.ComparisonTick; i++)
            {
                history.Step();
                yield return history.Fingerprint();
            }
        }

        public static void Verify(string file)
        {
            using var reader = File.OpenText(file);
            var tick = 0;
            foreach (var expected in Run())
            {
                tick++;
                if (reader.ReadLine() != expected) throw new InvalidDataException($"State mismatch at tick {tick}.");
            }
            if (reader.ReadLine() != null) throw new InvalidDataException("Unexpected parity data.");
        }
    }
}
