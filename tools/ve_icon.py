"""Vẽ icon ứng dụng Tốc độ mạng -> ../TocDoMang.ico (cạnh TocDoMang.cs), kèm ảnh xem trước nếu cần.

Chạy: python ve_icon.py [thư mục ảnh xem trước]
Mỗi cỡ vẽ riêng ở độ phân giải gấp 8 rồi thu nhỏ, để icon 16-24 px vẫn nét.
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw

DICH = Path(__file__).resolve().parents[1] / "TocDoMang.ico"
CO = [16, 20, 24, 32, 40, 48, 64, 128, 256]
NEN_TREN, NEN_DUOI = (24, 58, 94), (9, 24, 42)
CAM, XANH = (255, 185, 79), (92, 208, 255)


def mui_ten(d, cx, y0, y1, S, len_tren, mau):
    rong_dau, cao_dau, than = 0.30 * S, 0.24 * S, 0.11 * S
    if len_tren:
        dau = [(cx, y0), (cx - rong_dau / 2, y0 + cao_dau), (cx + rong_dau / 2, y0 + cao_dau)]
        than_hcn = [cx - than / 2, y0 + cao_dau - 1, cx + than / 2, y1]
    else:
        dau = [(cx, y1), (cx - rong_dau / 2, y1 - cao_dau), (cx + rong_dau / 2, y1 - cao_dau)]
        than_hcn = [cx - than / 2, y0, cx + than / 2, y1 - cao_dau + 1]
    d.polygon(dau, fill=mau)
    d.rectangle(than_hcn, fill=mau)


def ve(co):
    k = 8
    S = co * k
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    # Nền chuyển màu dọc trong ô bo góc
    nen = Image.new("RGBA", (S, S))
    dn = ImageDraw.Draw(nen)
    for y in range(S):
        t = y / (S - 1)
        dn.line([(0, y), (S, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip(NEN_TREN, NEN_DUOI)) + (255,))
    mask = Image.new("L", (S, S), 0)
    le = 0.03 * S if co >= 32 else 0
    ImageDraw.Draw(mask).rounded_rectangle([le, le, S - 1 - le, S - 1 - le], radius=0.22 * S, fill=255)
    im.paste(nen, (0, 0), mask)
    d = ImageDraw.Draw(im)
    y0, y1 = 0.17 * S, 0.83 * S
    mui_ten(d, 0.34 * S, y0, y1, S, True, CAM + (255,))
    mui_ten(d, 0.66 * S, y0, y1, S, False, XANH + (255,))
    return im.resize((co, co), Image.LANCZOS)


def main():
    anh = {c: ve(c) for c in CO}
    anh[256].save(DICH, format="ICO", sizes=[(c, c) for c in CO], append_images=[anh[c] for c in CO if c != 256])
    print("Đã ghi", DICH, DICH.stat().st_size, "byte")
    if len(sys.argv) > 1:
        out = Path(sys.argv[1])
        out.mkdir(parents=True, exist_ok=True)
        # Tờ xem trước: từng cỡ phóng 4 lần (điểm ảnh thật) trên nền tối và sáng
        rong = sum(c * 4 + 16 for c in CO[:7]) + 16
        to = Image.new("RGB", (rong, 2 * (64 * 4 + 32)), (32, 32, 32))
        ImageDraw.Draw(to).rectangle([0, 64 * 4 + 32, rong, to.height], fill=(238, 238, 238))
        for hang in range(2):
            x = 16
            for c in CO[:7]:
                to.paste(anh[c].resize((c * 4, c * 4), Image.NEAREST), (x, hang * (64 * 4 + 32) + 16), anh[c].resize((c * 4, c * 4), Image.NEAREST))
                x += c * 4 + 16
        to.save(out / "icon_xem_truoc.png")
        anh[256].save(out / "icon_256.png")


if __name__ == "__main__":
    main()
