using Godot;

namespace EarthB.Planet;

// Material chains belong to the model, so leaving a region also releases its coat resources.
internal static class DogCoat
{
    internal static void Wet(Material material, float length, float saturation)
    {
        // Water darkens the undercoat and collapses the longer guard hairs against the skin.
        var tint = Colors.White.Darkened(.21f * saturation);
        for (Material? layer = material; layer is ShaderMaterial hairs; layer = layer.NextPass)
        {
            hairs.SetShaderParameter("tint", tint);
            hairs.SetShaderParameter("length_m", length * (1 - .63f * saturation));
        }
    }

    internal static Material Fur(string colorHex, float length = .02f, bool wolf = false, bool skinned = false)
    {
        var coat = Landscape.Shader("coat");
        coat.SetShaderParameter("tint", new Color(colorHex));
        coat.SetShaderParameter("length_m", length);
        if (wolf) coat.SetShaderParameter("agouti", true);
        if (skinned) coat.SetShaderParameter("rest_coordinates", true);
        // Fill the undercoat first. Two sparse combed layers soften the silhouette at close range.
        if (length > .005f)
        {
            var tip = (ShaderMaterial)coat.Duplicate();
            var middle = (ShaderMaterial)coat.Duplicate();
            tip.SetShaderParameter("layer", 1f);
            middle.SetShaderParameter("layer", .49f);
            middle.NextPass = tip;
            coat.NextPass = middle;
        }
        return coat;
    }
}
