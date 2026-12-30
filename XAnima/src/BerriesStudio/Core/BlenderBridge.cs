using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace BerriesStudio.Core;

public static class BlenderBridge
{
    public static string? FindBlender()
    {
        string? env = Environment.GetEnvironmentVariable("BLENDER_EXE");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string[] candidates =
        {
            Path.Combine(pf, "Blender Foundation", "Blender 5.3", "blender.exe"),
            Path.Combine(pf, "Blender Foundation", "Blender 5.2", "blender.exe"),
            Path.Combine(pf, "Blender Foundation", "Blender 4.5", "blender.exe"),
            Path.Combine(pf, "Blender Foundation", "Blender 4.4", "blender.exe"),
            Path.Combine(pf, "Blender Foundation", "Blender", "blender.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string ConvertBlendToGlb(string blendPath)
    {
        string blender = FindBlender() ?? throw new FileNotFoundException("Blender не найден. Укажи путь через переменную BLENDER_EXE.");
        string tempDir = Path.Combine(Path.GetTempPath(), "BerriesStudio_BlendImport_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string glb = Path.Combine(tempDir, "converted.glb");
        string py = Path.Combine(tempDir, "convert.py");
        string input = PyString(Path.GetFullPath(blendPath));
        string output = PyString(glb);
        string script = $@"import bpy
bpy.ops.wm.open_mainfile(filepath={input})
try: bpy.ops.preferences.addon_enable(module='io_scene_gltf2')
except: pass
bpy.ops.export_scene.gltf(filepath={output}, export_format='GLB', export_apply=True)
";
        File.WriteAllText(py, script, new UTF8Encoding(false));
        Run(blender, new[] { "--background", "--python", py });
        if (!File.Exists(glb)) throw new InvalidOperationException("Blender не создал GLB при конвертации проекта.");
        // Move to a stable temp file; importer reads all embedded textures from the GLB.
        string stable = Path.Combine(Path.GetTempPath(), "BerriesStudio_" + Guid.NewGuid().ToString("N") + ".glb");
        File.Copy(glb, stable, true);
        try { Directory.Delete(tempDir, true); } catch { }
        return stable;
    }

    public static string ConvertFbxToGlb(string fbxPath)
    {
        string blender = FindBlender() ?? throw new FileNotFoundException("Blender не найден. Укажи путь через переменную BLENDER_EXE.");
        string tempDir = Path.Combine(Path.GetTempPath(), "BerriesStudio_FbxImport_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string glb = Path.Combine(tempDir, "converted.glb");
        string py = Path.Combine(tempDir, "convert.py");
        string input = PyString(Path.GetFullPath(fbxPath));
        string output = PyString(glb);
        string script = $@"import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
for addon in ('io_scene_fbx', 'io_scene_gltf2'):
    try: bpy.ops.preferences.addon_enable(module=addon)
    except: pass
bpy.ops.import_scene.fbx(filepath={input})
bpy.ops.export_scene.gltf(filepath={output}, export_format='GLB', export_apply=True)
";
        File.WriteAllText(py, script, new UTF8Encoding(false));
        Run(blender, new[] { "--background", "--python", py });
        if (!File.Exists(glb)) throw new InvalidOperationException("Blender не создал GLB при конвертации FBX.");
        string stable = Path.Combine(Path.GetTempPath(), "BerriesStudio_" + Guid.NewGuid().ToString("N") + ".glb");
        File.Copy(glb, stable, true);
        try { Directory.Delete(tempDir, true); } catch { }
        return stable;
    }

    public static void ExportAsBlend(SceneData scene, string blendPath)
    {
        string blender = FindBlender() ?? throw new FileNotFoundException("Blender не найден. Укажи путь через переменную BLENDER_EXE.");
        string tempDir = Path.Combine(Path.GetTempPath(), "BerriesStudio_BlendExport_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string objPath = Path.Combine(tempDir, "scene.obj");
            SceneExporter.ExportObj(scene, objPath);
            string py = Path.Combine(tempDir, "make_blend.py");
            string script = $@"import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
for addon in ('io_scene_fbx', 'io_scene_gltf2'):
    try: bpy.ops.preferences.addon_enable(module=addon)
    except: pass
bpy.ops.wm.obj_import(filepath={PyString(objPath)})
# Pack imported textures so the resulting .blend remains self-contained.
try: bpy.ops.file.pack_all()
except Exception: pass
bpy.ops.wm.save_as_mainfile(filepath={PyString(Path.GetFullPath(blendPath))})
";
            File.WriteAllText(py, script, new UTF8Encoding(false));
            Run(blender, new[] { "--background", "--python", py });
            if (!File.Exists(blendPath)) throw new InvalidOperationException("Blender не создал .blend файл.");
        }
        finally { try { Directory.Delete(tempDir, true); } catch { } }
    }

    public static void ExportAsGlb(SceneData scene, string glbPath)
    {
        string blender = FindBlender() ?? throw new FileNotFoundException("Blender не найден. Укажи путь через переменную BLENDER_EXE.");
        string tempDir = Path.Combine(Path.GetTempPath(), "BerriesStudio_GlbExport_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string objPath = Path.Combine(tempDir, "scene.obj");
            SceneExporter.ExportObj(scene, objPath);
            string py = Path.Combine(tempDir, "make_glb.py");
            string script = $@"import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
for addon in ('io_scene_fbx', 'io_scene_gltf2'):
    try: bpy.ops.preferences.addon_enable(module=addon)
    except: pass
bpy.ops.wm.obj_import(filepath={PyString(objPath)})
bpy.ops.export_scene.gltf(filepath={PyString(Path.GetFullPath(glbPath))}, export_format='GLB', export_apply=True)
";
            File.WriteAllText(py, script, new UTF8Encoding(false));
            Run(blender, new[] { "--background", "--python", py });
            if (!File.Exists(glbPath)) throw new InvalidOperationException("Blender не создал GLB файл.");
        }
        finally { try { Directory.Delete(tempDir, true); } catch { } }
    }

    public static void ExportAsFbx(SceneData scene, string fbxPath)
    {
        string blender = FindBlender() ?? throw new FileNotFoundException("Blender не найден. Укажи путь через переменную BLENDER_EXE.");
        string tempDir = Path.Combine(Path.GetTempPath(), "BerriesStudio_FbxExport_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string objPath = Path.Combine(tempDir, "scene.obj");
            SceneExporter.ExportObj(scene, objPath);
            string py = Path.Combine(tempDir, "make_fbx.py");
            string script = $@"import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
for addon in ('io_scene_fbx', 'io_scene_gltf2'):
    try: bpy.ops.preferences.addon_enable(module=addon)
    except: pass
bpy.ops.wm.obj_import(filepath={PyString(objPath)})
bpy.ops.export_scene.fbx(filepath={PyString(Path.GetFullPath(fbxPath))}, use_selection=False, object_types={{'MESH', 'EMPTY'}}, apply_scale_options='FBX_SCALE_ALL', bake_anim=False, path_mode='COPY', embed_textures=True)
";
            File.WriteAllText(py, script, new UTF8Encoding(false));
            Run(blender, new[] { "--background", "--python", py });
            if (!File.Exists(fbxPath)) throw new InvalidOperationException("Blender не создал FBX файл.");
        }
        finally { try { Directory.Delete(tempDir, true); } catch { } }
    }

    private static string PyString(string path) => JsonSerializer.Serialize(path);

    private static void Run(string exe, IEnumerable<string> args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить Blender.");
        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(300000))
        {
            try { process.Kill(true); } catch { }
            throw new TimeoutException("Blender не завершил операцию за 5 минут.");
        }
        Task.WaitAll(stdoutTask, stderrTask);
        string stdout = stdoutTask.Result;
        string stderr = stderrTask.Result;
        if (process.ExitCode != 0) throw new InvalidOperationException("Blender завершился с ошибкой.\n" + stdout + "\n" + stderr);
    }
}
