"""QA ekran görüntülerinden temas sayfası yapar: python Tools/qa_sheet.py <önek> [sütun] [genişlik]
Örnek: python Tools/qa_sheet.py menu_ 5 300  ->  StoreArt/raw/qa/_sheet_menu_.jpg"""
import glob, os, sys
from PIL import Image, ImageDraw

d = "StoreArt/raw/qa"
pre = sys.argv[1] if len(sys.argv) > 1 else ""
cols = int(sys.argv[2]) if len(sys.argv) > 2 else 5
w = int(sys.argv[3]) if len(sys.argv) > 3 else 300
files = sorted(f for f in glob.glob(os.path.join(d, pre + "*.png")))
h = int(w * 2340 / 1080)
rows = (len(files) + cols - 1) // cols
sheet = Image.new("RGB", (cols * w, rows * (h + 22)), (30, 30, 30))
dr = ImageDraw.Draw(sheet)
for i, f in enumerate(files):
    im = Image.open(f).convert("RGB").resize((w, h), Image.LANCZOS)
    x, y = (i % cols) * w, (i // cols) * (h + 22)
    sheet.paste(im, (x, y + 22))
    dr.text((x + 4, y + 4), os.path.basename(f)[:-4], fill=(255, 255, 0))
out = os.path.join(d, "_sheet_" + pre.replace("*", "") + ".jpg")
sheet.save(out, quality=85)
print(out, len(files))
