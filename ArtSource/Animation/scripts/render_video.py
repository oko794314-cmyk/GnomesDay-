import bpy, os
sc = bpy.context.scene
sc.render.resolution_percentage = 100
sc.render.image_settings.media_type = 'VIDEO'; sc.render.image_settings.file_format = 'FFMPEG'
sc.render.ffmpeg.format = 'MPEG4'; sc.render.ffmpeg.codec = 'H264'
sc.render.ffmpeg.constant_rate_factor = 'HIGH'
sc.render.filepath = r"C:\Users\182ze\Downloads\GnomesDay_Anim\renders\Rowan_anim_showcase_"
bpy.ops.render.render(animation=True)
print("RENDERED")
