import bpy
import json
import os
import sys
import traceback

def parse_args():
    values = {"fbx": None, "report": None, "reference": None}
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    i = 0
    while i < len(argv):
        key = argv[i]
        if key in ("--fbx", "--report", "--reference") and i + 1 < len(argv):
            values[key[2:]] = argv[i + 1]
            i += 2
        else:
            i += 1
    return values

def get_armatures(objects):
    return [obj for obj in objects if obj.type == "ARMATURE" and obj.data is not None]

def get_bone_names(armatures):
    names = set()
    for armature in armatures:
        for bone in armature.data.bones:
            names.add(bone.name)
    return names

def get_armature_modifier(mesh):
    for modifier in mesh.modifiers:
        if modifier.type == "ARMATURE" and modifier.object is not None:
            return modifier
    return None

def import_reference_armature(reference_path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=reference_path)
    imported = [obj for obj in bpy.data.objects if obj not in before]
    armatures = get_armatures(imported)
    if not armatures:
        raise RuntimeError("The exported Rust reference FBX contains no Armature object.")
    armature = max(armatures, key=lambda obj: len(obj.data.bones))
    return armature, imported

def auto_bind_mesh(mesh, armature):
    world = mesh.matrix_world.copy()
    for modifier in list(mesh.modifiers):
        if modifier.type == "ARMATURE":
            mesh.modifiers.remove(modifier)
    mesh.parent = None
    mesh.vertex_groups.clear()

    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    armature.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    mesh.matrix_world = world
    modifier = get_armature_modifier(mesh)
    if modifier is None or modifier.object != armature:
        raise RuntimeError("Automatic weights did not create an Armature modifier.")
    if len(mesh.vertex_groups) == 0:
        raise RuntimeError("Automatic weights produced no vertex groups.")
    return len(mesh.vertex_groups)

def remove_objects(objects, keep=None):
    keep = keep or set()
    for obj in list(objects):
        if obj in keep:
            continue
        try:
            bpy.data.objects.remove(obj, do_unlink=True)
        except Exception:
            pass

def main():
    args = parse_args()
    if not args["fbx"] or not args["report"] or not args["reference"]:
        raise RuntimeError("--fbx, --report and --reference are required.")

    if not os.path.isfile(args["reference"]):
        raise RuntimeError("Rust scientist reference FBX does not exist: " + args["reference"])

    initial_objects = list(bpy.context.scene.objects)
    custom_meshes = [obj for obj in initial_objects if obj.type == "MESH"]
    if not custom_meshes:
        raise RuntimeError("The .blend scene contains no mesh objects.")

    custom_armatures = get_armatures(initial_objects)
    skinned_meshes = [mesh for mesh in custom_meshes if get_armature_modifier(mesh) is not None]
    custom_bones = get_bone_names(custom_armatures)

    reference_armature, imported_reference_objects = import_reference_armature(args["reference"])
    reference_bones = set(bone.name for bone in reference_armature.data.bones)
    if not reference_bones:
        raise RuntimeError("The Rust scientist reference Armature has no bones.")

    missing_from_reference = sorted(custom_bones - reference_bones)
    auto_rigged = []
    auto_rig_errors = []

    # Use the user's existing rig when it is already bound and all its bone names
    # exist on the Rust scientist skeleton. Otherwise, rebind a temporary copy
    # of the user's meshes to the extracted Rust armature using Blender weights.
    needs_auto_rig = (len(skinned_meshes) != len(custom_meshes) or
                      len(custom_armatures) == 0 or
                      len(missing_from_reference) > 0)

    if needs_auto_rig:
        print("BERRIES_AUTO_RIG=START")
        for mesh in custom_meshes:
            try:
                groups = auto_bind_mesh(mesh, reference_armature)
                auto_rigged.append(mesh.name)
                print("BERRIES_AUTO_RIG_OK=" + mesh.name + " groups=" + str(groups))
            except Exception as exc:
                auto_rig_errors.append({"mesh": mesh.name, "error": str(exc)})
                print("BERRIES_AUTO_RIG_FAILED=" + mesh.name + " error=" + str(exc))

        # Keep the imported Rust armature and remove the old user/reference rigs
        # only after the new meshes have been attached to the native rig.
        for obj in list(initial_objects):
            if obj.type == "ARMATURE" and obj != reference_armature:
                try:
                    bpy.data.objects.remove(obj, do_unlink=True)
                except Exception:
                    pass

        # Remove the other imported reference objects, but keep the skeleton.
        remove_objects(imported_reference_objects, {reference_armature})
        reference_armature.name = "BerriesWanted_RustScientist_Armature"
        reference_armature.data.name = "BerriesWanted_RustScientist_Skeleton"
        final_armatures = [reference_armature]
        final_bones = get_bone_names(final_armatures)
    else:
        remove_objects(imported_reference_objects)
        final_armatures = custom_armatures
        final_bones = custom_bones

    final_skinned_meshes = [
        mesh for mesh in custom_meshes
        if get_armature_modifier(mesh) is not None
    ]
    missing_from_reference = sorted(final_bones - reference_bones)

    output_fbx = os.path.abspath(args["fbx"])
    os.makedirs(os.path.dirname(output_fbx), exist_ok=True)

    bpy.ops.object.select_all(action="DESELECT")
    export_objects = [obj for obj in bpy.context.scene.objects if obj.type in {"MESH", "ARMATURE"}]
    for obj in export_objects:
        obj.hide_set(False)
        obj.select_set(True)
    if export_objects:
        bpy.context.view_layer.objects.active = final_armatures[0] if final_armatures else export_objects[0]

    bpy.ops.export_scene.fbx(
        filepath=output_fbx,
        use_selection=True,
        object_types={"MESH", "ARMATURE"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        add_leaf_bones=False,
        use_armature_deform_only=False,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        path_mode="COPY",
        embed_textures=True,
        bake_anim=False
    )

    bundle_ready = (
        len(final_armatures) > 0 and
        len(final_skinned_meshes) == len(custom_meshes) and
        len(missing_from_reference) == 0 and
        len(auto_rig_errors) == 0 and
        os.path.isfile(output_fbx) and
        os.path.getsize(output_fbx) > 0
    )

    report = {
        "blend_file": bpy.data.filepath,
        "export_fbx": output_fbx,
        "export_fbx_bytes": os.path.getsize(output_fbx) if os.path.isfile(output_fbx) else 0,
        "scene_objects": len(initial_objects),
        "mesh_objects": [obj.name for obj in custom_meshes],
        "armature_objects": [obj.name for obj in final_armatures],
        "custom_bone_count": len(final_bones),
        "custom_bones": sorted(final_bones),
        "skinned_meshes": [obj.name for obj in final_skinned_meshes],
        "reference_fbx": os.path.abspath(args["reference"]),
        "reference_armature": reference_armature.name,
        "reference_bone_count": len(reference_bones),
        "matching_bone_count": len(final_bones & reference_bones),
        "missing_from_reference": missing_from_reference,
        "auto_rig_attempted": needs_auto_rig,
        "auto_rigged_meshes": auto_rigged,
        "auto_rig_errors": auto_rig_errors,
        "packed_images": [
            {"name": image.name, "packed": image.packed_file is not None, "filepath": image.filepath}
            for image in bpy.data.images
        ],
        "bundle_ready": bundle_ready
    }

    report_path = os.path.abspath(args["report"])
    os.makedirs(os.path.dirname(report_path), exist_ok=True)
    with open(report_path, "w", encoding="utf-8") as handle:
        json.dump(report, handle, ensure_ascii=False, indent=2)

    print("BERRIES_MODEL_REPORT=" + report_path)
    print("BERRIES_BUNDLE_READY=" + str(bundle_ready))
    print("BERRIES_MESHES=" + str(len(custom_meshes)))
    print("BERRIES_ARMATURES=" + str(len(final_armatures)))
    print("BERRIES_SKINNED_MESHES=" + str(len(final_skinned_meshes)))
    print("BERRIES_AUTO_RIGGED=" + str(len(auto_rigged)))
    print("BERRIES_AUTO_RIG_ERRORS=" + str(len(auto_rig_errors)))
    print("BERRIES_REFERENCE_BONES=" + str(len(reference_bones)))
    print("BERRIES_MISSING_BONES=" + str(len(missing_from_reference)))

if __name__ == "__main__":
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.exit(2)
