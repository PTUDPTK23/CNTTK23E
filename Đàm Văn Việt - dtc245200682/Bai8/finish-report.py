"""Embed unmodified command output and a reviewable image index in the report."""
from pathlib import Path
root=Path(__file__).resolve().parent
for p in (root/'evidence').glob('*.log'):
    raw=p.read_bytes()
    if raw.startswith(b'\xff\xfe'):
        p.write_text(raw.decode('utf-16'),encoding='utf-8')
report=root/'README.md'
text=report.read_text(encoding='utf-8').split('<!-- ACTUAL-OUTPUT -->')[0]
text+='\n<!-- ACTUAL-OUTPUT -->\n'
for name in ['docker-images.log','ps-OpsDemo.log','ps-EduSubmitCompose.log']:
    output='\n'.join(line.rstrip() for line in (root/'evidence'/name).read_text(encoding='utf-8').splitlines()).rstrip()
    text+='\n```text\n'+output+'\n```\n'
text+='\nLần audit ban đầu có **54 mục kỹ thuật đạt**; mục ảnh khi đó chỉ kiểm tra tồn tại/kích thước nên đã bỏ lọt B3 chụp sai cửa sổ. B3 đã được chạy/chụp lại; cả 20 ảnh đã được mở kiểm tra nội dung riêng, ghi ở [image-review.json](evidence/image-review.json). Sau kiểm chứng đã tắt container riêng của bài; xem [cleanup.log](evidence/cleanup.log) và [cleanup-image-fix.log](evidence/cleanup-image-fix.log). Muốn chạy lại dùng lệnh mục 2.\n'
report.write_text('\n'.join(line.rstrip() for line in text.splitlines())+'\n',encoding='utf-8')
images=sorted((root/'anh').glob('*.png'))
index='# Ảnh minh chứng Bài 8 — Đàm Văn Việt, dtc245200682\n\n'
index+='20 ảnh đã được mở kiểm tra nội dung từng tệp; B3 được chạy/chụp lại sau khi phát hiện chụp nhầm cửa sổ. Xem [biên bản kiểm tra ảnh](../evidence/image-review.json), README mục 7 và evidence/screenshot-manifest.json.\n\n'
for p in images:
    index+='## '+p.stem+'\n\n!['+p.stem+']('+p.name+')\n\n'
(root/'anh/README.md').write_text(index,encoding='utf-8')
