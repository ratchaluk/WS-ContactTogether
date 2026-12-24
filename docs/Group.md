# จัดการกลุ่ม (`GetGroup` / `AddGroup` / `UpdateGroup` / `DeleteGroup`) สำหรับ Frontend

ใช้ทำเมนู **กลุ่ม** ในหน้าผู้ดูแลระบบ: ดู เพิ่ม แก้ไข ลบ**หัวข้อกลุ่ม** (`TblUserGroup`)
**ไม่เกี่ยวกับสมาชิก** ไม่เพิ่ม/ย้าย/ลบพนักงานในกลุ่ม

> อ้างอิงโค้ด: `Controllers/AdminController.cs`, `Dtos/GroupResponse.cs`, `Dtos/CreateGroupRequest.cs`, `Dtos/UpdateGroupRequest.cs`
>
> **เพิ่มเมื่อ 30 พ.ย. 2026** ต้อง restart backend ก่อน (ตัวเก่าตอบ 404)
>
> **ย้ายจาก `/ListOfValues/` มาที่ `/Admin/` วันเดียวกัน** path เก่าตอบ 404 แล้ว แก้ที่ `lib/group/client.ts` (`fetch` และ `label` ใน `call()`)
> กติกาและรูปแบบข้อมูลไม่เปลี่ยน

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/Admin/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| ทำอะไร | Method และ path | สำเร็จ |
|---|---|---|
| ดู | `GET GetGroup` | 200 `GroupItem[]` |
| เพิ่ม | `POST AddGroup` | 201 `GroupItem` |
| แก้ไข / เปิดกลับ | `PUT UpdateGroup?id=` | 200 `GroupItem` |
| ลบ (ปิดใช้งาน) | `DELETE DeleteGroup?id=` | 200 `GroupItem` |

**ใช้ `GetGroup` เฉพาะหน้าจัดการ** drop-down ในฟอร์มส่งต่องานใช้ `ListOfValues/GetEmployeeGroup` เหมือนเดิม ([GetEmployeeGroup.md](GetEmployeeGroup.md))
เพราะ `GetGroup` มีกลุ่มที่ปิดแล้วและกลุ่มที่เลือกใช้ไม่ได้ปนอยู่

## 2. `GroupItem`

```json
{ "id": "5", "refId": "45", "name": "การคลัง… - Agent.", "isDefault": "F", "isEnable": "T" }
```

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | รหัสกลุ่ม (ตัวเลขในรูป string) |
| `refId` | string | กลุ่มหลัก `refId === id` = เป็นกลุ่มหลักเอง |
| `name` | string | ชื่อ (มีชื่อเดียว ไม่แยกภาษา) บางชื่อมีช่องว่างซ้อน ให้ยุบก่อนแสดง |
| `isDefault` | `"T"` / `"F"` | ตอนนี้ยังไม่มีหน้าจอไหนใช้ |
| `isEnable` | `"T"` / `"F"` | เปิด / ปิดใช้งาน |

## 3. แต่ละ API

### 3.1 `GET GetGroup?isEnable=`

ไม่บังคับ: `T` = เปิด, `F` = ปิด, ไม่ส่ง = ทั้งหมด ได้รายการเรียบเรียงตามชื่อ ไม่แบ่งหน้า (ราว 100 แถว)

กลุ่มย่อยที่เปิดอยู่บางตัวมีกลุ่มหลักที่ปิดแล้ว (17 ตัว จากข้อมูลเดิม) ถ้าส่ง `isEnable=T` จะไม่มีกลุ่มหลักของมันใน list
ให้โหลดทั้งหมดแล้วกรองฝั่งเว็บ หรือกันกรณีหากลุ่มหลักไม่เจอ

### 3.2 `POST AddGroup`

```json
{ "refId": "45", "name": "ชื่อกลุ่ม", "isDefault": "F" }
```

| Field | บังคับ | กฎ |
|---|---|---|
| `name` | ✔ | ไม่ว่าง ไม่เกิน 100 ตัวอักษร ตัดช่องว่างหัวท้ายให้ ซ้ำได้ |
| `refId` | | ไม่ส่ง / `null` / `""` = **กลุ่มหลัก** ส่ง = **กลุ่มย่อย** ต้องเป็น id ของกลุ่มหลักที่เปิดใช้งาน (มีได้ 2 ชั้น) |
| `isDefault` | | `T` / `F` ไม่ส่ง = `F` |

`id` ระบบออกให้ กลุ่มใหม่เปิดใช้งานทันที

### 3.3 `PUT UpdateGroup?id=`

```json
{ "name": "ชื่อใหม่", "isDefault": "F", "isEnable": "T" }
```

**ต้องส่งครบทั้ง 3 ช่อง** (ขาด = 400) ย้ายไปกลุ่มหลักอื่นไม่ได้ ใช้เปิดกลุ่มที่ลบไปแล้วกลับด้วย `isEnable: "T"`
เปิดกลุ่มย่อยที่กลุ่มหลักยังปิดอยู่ทำได้ แต่จะยังไม่ขึ้นใน drop-down จนกว่าจะเปิดกลุ่มหลัก

### 3.4 `DELETE DeleteGroup?id=`

**ไม่ได้ลบแถวจริง** แค่ปิดใช้งานเหมือนระบบเดิม สมาชิกและงานเก่าที่อ้างกลุ่มนี้ยังอยู่ กลุ่มที่ปิดแล้วลบซ้ำได้ 200

## 4. Error

| HTTP | เมื่อไร | Body |
|---|---|---|
| 400 | ข้อมูลผิด: `errors.Name` / `errors.RefId` / `errors.IsDefault` / `errors.IsEnable` / `errors.isEnable` (`GetGroup`) / `errors.id` | ProblemDetails |
| 401 | ไม่มี token, หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | บทบาทไม่มีสิทธิ์หน้า `Group` เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) | `{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }` |
| 404 | ไม่มีกลุ่มนี้ | `{ statusCode, message: "ไม่พบข้อมูลกลุ่ม" }` |
| 409 | ปิดกลุ่มหลัก (`DeleteGroup` หรือ `isEnable: "F"`) ทั้งที่ยังมีกลุ่มย่อยเปิดอยู่ | `{ statusCode, message: "ปิดใช้งานไม่ได้ เพราะยังมีกลุ่มย่อยที่เปิดใช้งานอยู่" }` แสดงให้ผู้ใช้ได้เลย |

## 5. โค้ดตัวอย่าง

```ts
export interface GroupItem {
  id: string;
  refId: string;
  name: string;
  isDefault: 'T' | 'F';
  isEnable: 'T' | 'F';
}

async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(`/api/backend/Admin/${path}`, {
    method,
    cache: 'no-store',
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined
  });
  if (res.ok) return res.json();
  const err = await res.json().catch(() => null);
  throw new Error(err?.message ?? 'ทำรายการไม่สำเร็จ'); // 404 / 409 มี message ไทย, 400 ดู err.errors
}

export const getGroups = () => call<GroupItem[]>('GET', 'GetGroup');
export const addGroup = (b: { refId?: string | null; name: string; isDefault?: 'T' | 'F' }) =>
  call<GroupItem>('POST', 'AddGroup', b);
export const updateGroup = (id: string, b: Pick<GroupItem, 'name' | 'isDefault' | 'isEnable'>) =>
  call<GroupItem>('PUT', `UpdateGroup?id=${encodeURIComponent(id)}`, b);
export const deleteGroup = (id: string) =>
  call<GroupItem>('DELETE', `DeleteGroup?id=${encodeURIComponent(id)}`);
```

หลังเพิ่ม/แก้/ลบ ให้โหลด `GetGroup` ใหม่ และ `reload()` ของ `useEmployeeGroups` ด้วย เพราะ `useLookup` cache drop-down กลุ่มไว้
