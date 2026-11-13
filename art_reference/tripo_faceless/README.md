# Tripo などの画像→3D生成に渡す4面図（顔なし）

`Tools/prepare_projection.py` の出力（handoff の `<key>_model_sheet.png` から切り出し、顔を消したもの）を、白背景・1024×1024・同じ縮尺・足元をそろえて並べ直したもの。

- 顔は表情アトラスで貼るので、3D モデルには顔を作らない（Q-40）
- マルチビュー生成: front / left / back / right をそれぞれの枠へ
- 生成した GLB は `Tools/blender/` のパイプラインで整えて FBX にする（docs/15 §4.6.1）
