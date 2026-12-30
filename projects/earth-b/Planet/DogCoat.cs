using Godot;

namespace EarthB.Planet;

// Material chains belong to the model, so leaving a region also releases its coat resources.
internal static class DogCoat
{
    internal static Material Fur(string colorHex, float length = .02f)
    {
        var coat = Landscape.Shader("coat");
        coat.SetShaderParameter("tint", new Color(colorHex));
        coat.SetShaderParameter("length_m", length);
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
