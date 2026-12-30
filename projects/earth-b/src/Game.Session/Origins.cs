using System;
using System.IO;
using System.Linq;

namespace EarthB.Session;

public enum Settlement { Wilderness, Camp, Hamlet, Farming, Village }

// Times are compressed for play. A mobile band and an established village never own the same people.
public sealed partial class Biosphere
{
    public const int Pioneers = 18;
    private const int HabitatTarget = 108, ProvisionsTarget = 84, MinimumCampDays = 7;
    private readonly int[] settledAt = new int[Count];
    private int habitat, provisions, daysAtCamp;
    public int Camp { get; private set; } = -1;
    public int PreferredSite { get; private set; } = -1;
    public int FirstVillage { get; private set; } = -1;
    public int FocusSite => Camp >= 0 ? Camp : FirstVillage >= 0 ? FirstVillage :
        Villages > 0 ? Array.FindIndex(Town, n => n > 0) : PreferredSite;
    public int PeopleAt(int cell) => Camp == cell ? Pioneers : Residents[cell];
    public int WildProgress => habitat * 100 / HabitatTarget;
    public int CampProgress => provisions * 100 / ProvisionsTarget;
    public Settlement Epoch => FocusSite < 0 ? Settlement.Wilderness : CultureAt(FocusSite);

    public Settlement CultureAt(int cell)
    {
        if ((uint)cell >= Count) return Settlement.Wilderness;
        if (cell == Camp) return Settlement.Camp;
        if (Town[cell] == 0) return Settlement.Wilderness;
        var age = Tick - settledAt[cell];
        if (settledAt[cell] < 0) return Settlement.Village; // already inhabited in a version 1 save
        if (!ReadyToFarm(cell)) return Settlement.Hamlet;
        var fields = false;
        for (var d = 0; d < 8; d++) fields |= Farms[Neighbor(cell, d)];
        if (!fields) return Settlement.Hamlet;
        return age < 40 * TicksPerDay || Residents[cell] < 35 ? Settlement.Farming : Settlement.Village;
    }

    private bool ReadyToFarm(int cell) => settledAt[cell] < 0 || Tick - settledAt[cell] >= 12 * TicksPerDay;

    private bool CanGuide(int cell) => Town[cell] == 0 && cell != PreferredSite && cell != Camp &&
        (Villages == 0 || SourceCommunity() >= 0);

    private int SourceCommunity()
    {
        var source = -1;
        foreach (var i in land)
            if (Residents[i] >= Migrants + 20 && (source < 0 || Residents[i] > Residents[source]))
                source = i;
        return source;
    }

    private void Guide(int cell)
    {
        if (Villages == 0)
        {
            // A beacon directs the next group. It cannot create people, houses or agriculture.
            PreferredSite = cell;
            return;
        }
        var source = SourceCommunity();
        SetPopulation(source, Residents[source] - Migrants);
        Settle(cell, Migrants);
    }

    private int Food(int site)
    {
        // Rivers and lakes offer the band a reliable drinking and fishing site.
        var total = Moisture[site] + Terrain.Fertility(site) + Forest[site] / 3 +
            (int)(22 * Hydrography.Freshwater(site));
        for (var d = 0; d < 8; d++)
        {
            var neighbor = Neighbor(site, d);
            total += (Moisture[neighbor] + Forest[neighbor]) / 12;
        }
        return total;
    }

    // Autonomous migration needs two fields. Even a well-watered island can lack space for them.
    private bool HasRoomForFields(int site)
    {
        var plots = 0;
        for (var d = 0; d < 8; d++)
            if (Terrain.Habitable(Neighbor(site, d)) && ++plots == 2) return true;
        return false;
    }

    private int Cradle()
    {
        // Search within east Africa. Local water and food, including rain from the player, decide the site.
        var site = -1;
        var score = 0;
        foreach (var i in land)
        {
            var x = i % Width;
            var y = i / Width;
            if (x is < 74 or > 79 || y is < 27 or > 35 || Moisture[i] < 35 || !HasRoomForFields(i)) continue;
            var value = Food(i) + Roll(i, 711, 9);
            if (value <= score) continue;
            score = value;
            site = i;
        }
        return site;
    }

    private void Dawn()
    {
        if (Camp < 0)
        {
            var cradle = Cradle();
            if (cradle < 0) return;
            habitat = Math.Min(HabitatTarget, habitat + Math.Clamp((Food(cradle) - 65) / 16, 1, 10));
            if (habitat < HabitatTarget) return;
            Camp = PreferredSite >= 0 ? PreferredSite : cradle;
            PreferredSite = -1;
            Population += Pioneers;
            return;
        }
        daysAtCamp++;
        if (PreferredSite >= 0)
        {
            MoveBand(PreferredSite);
            PreferredSite = -1;
        }
        if (daysAtCamp >= MinimumCampDays && !HasRoomForFields(Camp))
        {
            var refuge = Cradle();
            if (refuge >= 0) MoveBand(refuge);
            return;
        }
        if (Moisture[Camp] < 29 || Food(Camp) < 112)
        {
            // Move towards richer ground when a pool dries up. Seek a new catchment if stranded.
            var best = Camp;
            for (var d = 0; d < 8; d++)
            {
                var candidate = Neighbor(Camp, d);
                if (Terrain.Habitable(candidate) && Food(candidate) > Food(best)) best = candidate;
            }
            var refuge = daysAtCamp >= 5 ? Cradle() : -1;
            if (refuge >= 0) best = refuge;
            if (best != Camp) MoveBand(best);
            return;
        }
        provisions = Math.Min(ProvisionsTarget, provisions + Math.Clamp((Food(Camp) - 90) / 12, 2, 11));
        if (provisions < ProvisionsTarget || daysAtCamp < MinimumCampDays) return;
        FirstVillage = Camp;
        Population -= Pioneers;
        Camp = -1;
        provisions = daysAtCamp = habitat = 0;
        Settle(FirstVillage, Pioneers);
    }

    private void MoveBand(int destination)
    {
        Camp = destination;
        daysAtCamp = 0;
        provisions /= 2;
    }

    private void WriteOrigins(BinaryWriter writer)
    {
        writer.Write(habitat);
        writer.Write(provisions);
        writer.Write(daysAtCamp);
        writer.Write(Camp);
        writer.Write(PreferredSite);
        writer.Write(FirstVillage);
        foreach (var i in land)
            if (Town[i] > 0) writer.Write(settledAt[i]);
    }

    private void ReadOrigins(BinaryReader reader, int version)
    {
        if (version == 1)
        {
            foreach (var i in land)
                if (Town[i] > 0) settledAt[i] = -1;
            return;
        }
        habitat = reader.ReadInt32();
        provisions = reader.ReadInt32();
        daysAtCamp = reader.ReadInt32();
        Camp = reader.ReadInt32();
        PreferredSite = reader.ReadInt32();
        FirstVillage = reader.ReadInt32();
        bool Valid(int i) => i == -1 || (uint)i < Count && Terrain.Habitable(i);
        if (!Valid(Camp) || !Valid(PreferredSite) || !Valid(FirstVillage) ||
            (uint)habitat > HabitatTarget || (uint)provisions > ProvisionsTarget ||
            (uint)daysAtCamp > Tick / TicksPerDay ||
            (FirstVillage >= 0 && Town[FirstVillage] == 0) ||
            (Villages > 0 && (Camp != -1 || PreferredSite != -1 || habitat != 0)) ||
            (Camp == -1 && (daysAtCamp != 0 || provisions != 0 || habitat == HabitatTarget)) ||
            (Camp >= 0 && (habitat != HabitatTarget || Camp == PreferredSite)))
            throw new InvalidDataException("Invalid settlement history.");
        if (Camp >= 0) Population += Pioneers;
        foreach (var i in land)
        {
            if (Town[i] == 0) continue;
            var day = reader.ReadInt32();
            if (day < -1 || day > Tick) throw new InvalidDataException("Invalid settlement date.");
            settledAt[i] = day;
        }
    }
}
