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
text+='\nKết quả audit: **54 mục đạt** trước khi tắt hệ thống. Sau khi lưu bằng chứng, đã chạy `docker compose down` riêng cho cả hai dự án, giữ volume RabbitMQ và không dừng container của bài khác; xem [cleanup.log](evidence/cleanup.log). Muốn chạy lại dùng lệnh mục 2.\n'
report.write_text('\n'.join(line.rstrip() for line in text.splitlines())+'\n',encoding='utf-8')
images=sorted((root/'anh').glob('*.png'))
index='# Ảnh minh chứng Bài 8 — Đàm Văn Việt, dtc245200682\n\n'
index+='20 ảnh chụp màn hình thật. Xem README mục 7 để đối chiếu bước, và evidence/screenshot-manifest.json để kiểm tra tên/kích thước/checksum.\n\n'
for p in images:
    index+='## '+p.stem+'\n\n!['+p.stem+']('+p.name+')\n\n'
(root/'anh/README.md').write_text(index,encoding='utf-8')
