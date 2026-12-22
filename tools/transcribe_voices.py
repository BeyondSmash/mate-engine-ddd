import glob
import json
import os
from faster_whisper import WhisperModel

AUDIO_DIR = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_audio"
OUT_JSON = os.path.join(AUDIO_DIR, "transcripts_ja.json")

files = sorted(glob.glob(os.path.join(AUDIO_DIR, "vo_hero_*.wav")))
print(f"Found {len(files)} voice files to transcribe", flush=True)

model = WhisperModel("small", device="cpu", compute_type="int8", cpu_threads=os.cpu_count() or 8)

results = []
for idx, fpath in enumerate(files, 1):
    fname = os.path.basename(fpath)
    char = "Momo" if "dm00" in fname else ("Okarun" if "do00" in fname else "Unknown")
    segs, _ = model.transcribe(fpath, language="ja", task="transcribe", beam_size=1, vad_filter=False)
    ja_text = "".join(s.text for s in segs).strip()
    results.append({
        "file": fname,
        "character": char,
        "ja": ja_text,
    })
    if idx % 30 == 0 or idx == len(files):
        print(f"  [{idx}/{len(files)}] {fname} -> {ja_text}", flush=True)

with open(OUT_JSON, "w", encoding="utf-8") as f:
    json.dump(results, f, indent=2, ensure_ascii=False)
print(f"Done! Saved {len(results)} JP transcripts to {OUT_JSON}", flush=True)
