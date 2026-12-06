using Godot;

namespace Banished2.Game.Art;

/// <summary>Materials shared by everything built with <see cref="ModelBuilder"/>.</summary>
public static class ArtMaterials
{
    private static readonly StringName AlbedoArray = "albedo_array";
    private static readonly StringName NormalArray = "normal_array";
    private static ShaderMaterial? _model;

    /// <summary>Textured, lit, snow-catching: buildings, props, the cart.</summary>
    public static ShaderMaterial Model => _model ??= Create("res://shaders/model.gdshader");

    private static ShaderMaterial Create(string shader)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(shader) };
        material.SetShaderParameter(AlbedoArray, TextureLibrary.Albedo);
        material.SetShaderParameter(NormalArray, TextureLibrary.Normal);
        return material;
    }
}
