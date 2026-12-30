"""Refresh marked output/gallery blocks while preserving the authored READMEs."""
from pathlib import Path

root = Path(__file__).resolve().parent


def refresh_block(path, marker, content):
    text = path.read_text(encoding='utf-8')
    start, end = f'<!-- {marker}:START -->', f'<!-- {marker}:END -->'
    if text.count(start) != 1 or text.count(end) != 1:
        raise ValueError(f'Missing or duplicate {marker} markers in {path.name}')
    before, remainder = text.split(start, 1)
    _, after = remainder.split(end, 1)
    path.write_text(before + start + '\n\n' + content.strip() + '\n\n' + end + after,
                    encoding='utf-8')


output = []
for name in ['docker-images.log', 'ps-OpsDemo.log', 'ps-EduSubmitCompose.log']:
    raw = (root / 'evidence' / name).read_bytes()
    encoding = 'utf-16' if raw.startswith(b'\xff\xfe') else 'utf-8-sig'
    text = '\n'.join(line.rstrip() for line in raw.decode(encoding).splitlines()).strip()
    output.append('```text\n' + text + '\n```')
refresh_block(root / 'README.md', 'DOCKER-OUTPUT', '\n\n'.join(output))

captions = {
    'B1': 'Hai tiến trình OpsDemo: BackendWorker và WebApi; GET /api/status trả HTTP 200.',
    'B2': 'Hai container OpsDemo healthy; RunMode là docker-compose.',
    'B3': 'Backend trả lỗi hai lần; WebApi retry và trả HTTP 200 với elapsedMs=2726.',
    'B4': 'Bốn container EduSubmit, ba health check thành công và các cổng đã publish.',
    'B5': 'Máy khách nhận điểm bài 68210 qua SignalR; RabbitMQ có tên kết nối và node mang MSSV.',
    'B6': 'VS Code REST Client: bài 68201 trả HTTP 200, Graded, score 8, đúng studentId.',
    'B7': 'BT4: Analytics nhận received/graded cho bài 68209 và có binding riêng.',
    'O1': 'Build solution thành công; xem hai project và thông tin StudentInfo.',
    'O4': 'Ba lượt chạy xác nhận ưu tiên appsettings, biến môi trường và dòng lệnh.',
    'O5': 'Backend tắt: liveness 200, readiness 503; sau start, readiness trở lại 200.',
    'O7': 'Dockerfile hai giai đoạn, health probe và danh sách image OpsDemo.',
    'O11': 'Transcript stop/kill: exit 0 và 137; số đo bộ nhớ Backend và WebApi.',
    'E3': 'Các Dockerfile/image EduSubmit và cấu hình MSSV, cổng trong .env.',
    'PT1a': 'Không có key: job 68201 tạo task #1 và #2, tổng task từ 0 lên 2.',
    'PT1b': 'Có key: job 68202 dùng task #3, replay=true, tổng task từ 2 lên 3.',
    'PT2a': 'Worker tắt: queue Ready=3; máy khách hết thời gian chờ thông báo.',
    'PT2b': 'Worker bật lại và chấm lần lượt các bài 68204, 68205, 68206.',
    'PT3a': 'RabbitMQ tắt: POST trả 503 nhưng /health vẫn trả 200.',
    'PT3b': 'RabbitMQ phục hồi: máy khách nhận score 8 cho bài 68208.',
    'PT4': 'Transcript cấu hình localhost, worker Exited (139), Connection refused và trả lại rabbitmq.',
}
gallery = []
for name, caption in captions.items():
    if not (root / 'anh' / f'{name}.png').is_file():
        raise FileNotFoundError(f'Missing screenshot: {name}')
    gallery.append(f'## {name}\n\n{caption}\n\n![{name}]({name}.png)')
refresh_block(root / 'anh' / 'README.md', 'GALLERY', '\n\n'.join(gallery))
