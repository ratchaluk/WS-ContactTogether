# Session และอายุ token (สำหรับ frontend)

ตั้งแต่ 2 ธ.ค. 2026 การ login เปิด session ใน `TblSession` และทุกการเรียก API ที่ใช้ token จะต่ออายุ session นั้นเอง
(ReSignToken) **frontend ไม่ต้องเปลี่ยน token และไม่ต้องเรียก endpoint เพิ่ม**

## กติกา

| เรื่อง | ค่า |
|---|---|
| ไม่มีการเรียก API เลย | session หมดอายุหลัง **60 นาที** (`Session:IdleMinutes`) |
| ใช้งานต่อเนื่อง | session อยู่ได้นานสุด **12 ชั่วโมง** นับจาก login (`Jwt:ExpiresMinutes` = 720) = `expiresAtUtc` ใน response ของ login |
| logout | session จบทันที ใช้ token เดิมไม่ได้อีก (ทุก instance ของ API) |
| session จบแล้ว | ทุก endpoint ที่ต้อง login ตอบ **401** body ว่าง ให้พาไปหน้า login |

- `expiresAtUtc` คือเวลาสูงสุด ไม่ใช่เวลาที่ session จะหมด session อาจหมดก่อนถ้าไม่ได้ใช้งาน 60 นาที
  อย่าตั้ง timer logout จาก `expiresAtUtc` อย่างเดียว ให้ดู 401 เป็นหลัก
- เวลาหมดอายุถูกเลื่อนอย่างมากนาทีละครั้ง (`Session:ReSignIntervalSeconds` = 60) จึงอาจคลาดจากการเรียกครั้งสุดท้ายได้ไม่เกิน 1 นาที
- `GET /Home/InboxStream` **ไม่นับเป็นการใช้งาน** (EventSource ต่อใหม่เองทุก 30 นาที ถ้านับ หน้าที่เปิดค้างไว้จะไม่มีวันหมดอายุ)
  stream ปิดเองเมื่อ session หมด แล้วการต่อใหม่จะได้ 401
- token ที่ออกก่อนวันที่ deploy ไม่มี session จะได้ 401 ทุกคนต้อง login ใหม่ 1 ครั้ง

## สิ่งที่บันทึก (backend)

`TblLoginHistory` 1 แถวต่อการ login ของพนักงานที่มีอยู่จริง

| Remark | เมื่อ |
|---|---|
| `Success` | login สำเร็จ |
| `Failed: wrong password` | รหัสผ่านผิด |
| `Failed: account disabled` | บัญชีถูกปิด |
| `Failed: account expired` | บัญชีหมดอายุ (`DateExpire`) |

ชื่อผู้ใช้ที่ไม่มีในระบบไม่บันทึก (`EmployeeId` เป็น NOT NULL) มีแค่ใน log ของ API

`TblSession` 1 แถวต่อการ login สำเร็จ

| คอลัมน์ | ค่า |
|---|---|
| `Id` | `jti` ของ token |
| `EmployeeId` | พนักงานที่ login |
| `ServerName` | `User-Agent` ของ browser (ตัดที่ 100 ตัวอักษร) browser ไม่ส่งชื่อเครื่องให้ server จึงใช้ค่านี้แทน |
| `SessionTime` | เวลา login |
| `TokenHash` | SHA-256 ของ token (hex 64 ตัว) **ไม่เก็บ token จริง** คนที่อ่านตารางได้จึงเอาไป login แทนไม่ได้ |
| `LastActiveAt` | การเรียกล่าสุดที่บันทึก |
| `ExpiresAt` | เวลาที่ session หมด (logout = เวลาที่ logout) |
| `IpAddress` | ค่าแรกของ `X-Forwarded-For` ถ้ามี (ผ่าน Vercel rewrite) ไม่งั้น IP ที่ต่อเข้ามา ค่านี้ client ปลอมได้ ใช้เป็นข้อมูลประกอบเท่านั้น |

เวลาทุกคอลัมน์เป็นเวลาไทยของเครื่อง server (`DateTime.Now`) เหมือน `TblService`
