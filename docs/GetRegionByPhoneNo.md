# ภูมิภาคของเบอร์โทร (`GET /ListOfValues/GetRegionByPhoneNo`) สำหรับ Frontend

คืนภูมิภาค (`TblRegion`) ของเบอร์โทร เช่น แสดงภูมิภาคในหน้ารับสายก่อนบันทึก

> อ้างอิงโค้ด: `Controllers/ListOfValuesController.cs`, `Helper/RegionLookup.cs`, `Dtos/RegionByPhoneNoResponse.cs`

## 1. Request

| | |
|---|---|
| Method | `GET` |
| Auth | **ต้องใช้ token**: `Authorization: Bearer <token>` |
| Query | `phoneNo` (บังคับ) |
| URL จาก Next.js | `/api/backend/ListOfValues/GetRegionByPhoneNo?phoneNo=021234567` |

รับเบอร์ที่มีขีด ช่องว่าง วงเล็บ จุด และ `+66` / `66` ได้ ใช้ `URLSearchParams` สร้าง query เสมอ (`+` ต้องเป็น `%2B`)

## 2. กติกา

ใช้แค่**เลข 3 ตัวแรก** ไม่ตรวจความยาวของเบอร์ จึงเรียกได้ตั้งแต่ผู้ใช้พิมพ์ครบ 3 ตัว

1. หาเลขนำหน้าใน `TblPhoneRegion` ที่ตรง (ยาวที่สุดก่อน) เช่น `053` = เหนือ, `02` = กรุงเทพและปริมณฑล (ทุกเบอร์ที่ขึ้นต้น 02)
2. ขึ้นต้นด้วย `033`, `06`, `08`, `09` = มือถือ
3. นอกนั้น (เช่น `1111`, `012`, อีเมล, พิมพ์ไม่ถึง 3 ตัว) = 404

## 3. Response

| HTTP | เมื่อไร | Body |
|---|---|---|
| 200 | พบ | `{ "regionId": "16578645-85ec-f111-8e93-96f1f7a12f5e", "regionName": "กรุงเทพและปริมณฑล" }` |
| 400 | ไม่ส่ง `phoneNo` หรือว่าง | ProblemDetails |
| 401 | ไม่มี token, token หมดอายุ หรือ logout แล้ว | ว่าง |
| 404 | ไม่พบภูมิภาค (เป็นกรณีปกติ ไม่ใช่ error ของระบบ) | `{ "statusCode": 404, "message": "ไม่พบภูมิภาคของเบอร์โทรนี้" }` |

`AddNewContact` และ `AddNewAccount` หาภูมิภาคด้วยกติกานี้ให้เอง จึงไม่จำเป็นต้องเรียก API นี้ก่อนบันทึก
