# กลุ่ม (`GET /ListOfValues/GetEmployeeGroup`) สำหรับ Frontend

Master data ของตาราง **`TblUserGroup`** (กลุ่มพนักงาน) ได้กลุ่มที่เปิดใช้งาน **ทั้งหมดในครั้งเดียว**
เป็น 2 ชั้นผ่าน `refId` แบบเดียวกับ `GetOrganization` ([GetOrganization.md](GetOrganization.md)) ใช้ได้ 3 ที่:

| ใช้ที่ไหน | ทำอย่างไร | สถานะ |
|---|---|---|
| ฟอร์มส่งต่องาน: drop-down **กลุ่ม** → ผู้รับ | ส่ง `id` เป็น `groupId` ของ [AddNewServiceOperations](AddNewServiceOperations.md) / [UpdateServiceOperations](UpdateServiceOperations.md) และโหลดผู้รับจาก [GetEmployeeByGroup](GetEmployeeByGroup.md) | frontend ทำแล้ว |
| แสดง**ชื่อกลุ่ม**จาก `groupId` | หาใน list ด้วย `id` | frontend ทำแล้ว |
| หน้าผู้ดูแลระบบ เมนู **กลุ่ม** | จัดการกลุ่มใช้ [Group.md](Group.md) ดูสมาชิกตามข้อ 3.2 | **ยังไม่ได้ทำ** |

> อ้างอิงโค้ด: `Controllers/ListOfValuesController.cs` (`GetEmployeeGroup`), `Dtos/EmployeeGroupResponse.cs`
>
> ปรับ 30 พ.ย. 2026: **API ไม่เปลี่ยน** เพิ่มตารางเทียบคอลัมน์ (2.3), แถวที่ไม่ถูกส่งมา (2.4), เมนูกลุ่มในหน้าผู้ดูแลระบบ (3.2)
> และแก้โค้ดตัวอย่างให้ใช้ของที่มีอยู่ใน `mui-next-gcc` ตัวเลขทั้งหมดนับจากฐานข้อมูลวันเดียวกัน

---

## 1. ภาพรวม

| | |
|---|---|
| Method | `GET` |
| Auth | **ต้องใช้ token** (`proxy.ts` แนบให้อัตโนมัติเมื่อเรียกผ่าน `/api/backend`) |
| Query | ไม่มี |
| Backend (dev) | `http://localhost:5018/ListOfValues/GetEmployeeGroup` |
| URL จาก Next.js | `/api/backend/ListOfValues/GetEmployeeGroup` |

| HTTP | เมื่อไร | Body |
|---|---|---|
| 200 | สำเร็จ (รวมกรณีไม่มีข้อมูล `[]`) | `EmployeeGroupItem[]` |
| 401 | ไม่มี token, token หมดอายุ หรือ logout แล้ว | ว่าง |

---

## 2. Response

### 2.1 รูปแบบ

200 ตอบเป็น **array ตรง ๆ เรียงตามชื่อ** (ตอนนี้ 28 รายการ: กลุ่มหลัก 12 กลุ่มย่อย 16)

| Field | Type | ความหมาย |
|---|---|---|
| `id` | string | รหัสกลุ่ม เป็นตัวเลขในรูป string เช่น `"5"` **ส่งกลับเป็น string ตามที่ได้** |
| `refId` | string | รหัสกลุ่มหลัก (ดู 2.2) |
| `name` | string | ชื่อกลุ่ม คืนตามที่เก็บไว้ บางชื่อมีช่องว่างซ้อน เช่น `"…อิสระ  - Agent."` |

ทุก field มีค่าเสมอ ไม่มี `null`

```json
[
  { "id": "79", "refId": "79", "name": "1212" },
  { "id": "77", "refId": "77", "name": "claim" },
  { "id": "81", "refId": "77", "name": "claim - Agent." },
  { "id": "80", "refId": "77", "name": "claim - Sup." },
  { "id": "70", "refId": "70", "name": "QA" },
  { "id": "45", "refId": "45", "name": "การคลัง /พาณิชย์/อุตสาหกรรม/วัฒนธรรม/อิสระ" },
  { "id": "5",  "refId": "45", "name": "การคลัง /พาณิชย์/อุตสาหกรรม/วัฒนธรรม/อิสระ  - Agent." },
  { "id": "6",  "refId": "45", "name": "การคลัง /พาณิชย์/อุตสาหกรรม/วัฒนธรรม/อิสระ  - Chief/Sup." }
]
```

ข้อมูลจริงตัดมาบางส่วน **อย่า hard-code รายการหรือ id** ในหน้าเว็บ

### 2.2 `refId` สัมพันธ์กันอย่างไร

| ชั้น | วิธีดู | จำนวน | ตัวอย่าง |
|---|---|---|---|
| กลุ่มหลัก | `refId === id` (ชี้ที่ตัวเอง) | 12 | 1212, claim, QA, การคลัง /พาณิชย์/… |
| กลุ่มย่อย | `refId` = `id` ของกลุ่มหลัก | 16 | การคลัง… - Agent., การคลัง… - Chief/Sup. |

```
การคลัง /พาณิชย์/อุตสาหกรรม/วัฒนธรรม/อิสระ   id = "45"  refId = "45"   ← กลุ่มหลัก
 ├─ … - Agent.                              id = "5"   refId = "45"
 └─ … - Chief/Sup.                          id = "6"   refId = "45"
QA                                          id = "70"  refId = "70"   ← กลุ่มหลักที่ไม่มีกลุ่มย่อย เลือกได้เลย
```

- **กลุ่มหลักที่มีกลุ่มย่อย** (เช่น การคลัง…, claim, Language, Training): ให้ผู้ใช้เลือกกลุ่มย่อยเหมือนระบบเดิม
  เพราะพนักงานอยู่ในกลุ่มย่อย (มีแค่ Training ที่มีสมาชิกในกลุ่มหลักโดยตรง 1 คน)
- **กลุ่มหลักที่ไม่มีกลุ่มย่อย** (1212, QA, QS, การให้บริการแผนที่เพื่อการเดินทาง): เลือกกลุ่มหลักนั้นได้เลย
- กลุ่มหลักของกลุ่มย่อยทุกตัวอยู่ใน list เสมอ ไม่ต้องกันกรณีหากลุ่มหลักไม่เจอ

### 2.3 คอลัมน์ของ `TblUserGroup` กับ API

| คอลัมน์ | ใน API | หมายเหตุ |
|---|---|---|
| `GroupId` | `id` | `int` ในตาราง แต่ส่งเป็น string เพราะ `groupId` ของงานเก็บเป็นข้อความ |
| `RefGroupId` | `refId` | `int` ในตาราง ส่งเป็น string |
| `GroupName` | `name` | มีชื่อเดียว ไม่แยกไทย/อังกฤษ |
| `Enable` | ไม่ส่ง | ใช้กรอง ทุกแถวที่ได้คือ `T` |
| `IsDefault` | ไม่ส่ง | กลุ่มที่เป็น `T` มีกลุ่มเดียวคือ "test" ซึ่งปิดแล้ว จึง**ไม่มีค่าเริ่มต้น** drop-down เริ่มที่ "ยังไม่เลือก" |
| `Created`, `CreatedBy`, `LastUpdated`, `LastUpdatedBy` | ไม่ส่ง | |

### 2.4 แถวที่ไม่ถูกส่งมา

ตารางมี 96 แถว ได้มา 28 แถว:

| แถว | จำนวน | ส่งมาไหม |
|---|---|---|
| เปิดใช้งาน และกลุ่มหลักเปิดใช้งาน | 28 | ส่ง |
| เปิดใช้งาน แต่**กลุ่มหลักถูกปิด** | 17 | ไม่ส่ง (ระบบเดิมก็ไม่แสดง) |
| ปิดใช้งาน | 51 | ไม่ส่ง |

ผลกับหน้าจอ:

- **พนักงานบางคนเลือกเป็นผู้รับไม่ได้** พนักงานที่เปิดใช้งาน 419 คน อยู่ในกลุ่มที่ส่งมา 292 คน อีก 40 คนอยู่เฉพาะในกลุ่มที่ไม่ถูกส่งมา
  ("คลัง-สำนักนายกฯ-พาณิชย์ - Agent." 18 คน, "มหาดไทย-พัฒนาสังคม - Agent." 17 คน, "System Admin" 5 คน) และ 87 คนไม่มีกลุ่ม
  ถ้าผู้ใช้แจ้งว่าหาชื่อผู้รับไม่เจอ ให้ดูข้อนี้ก่อน เป็นเรื่องของข้อมูล ไม่ใช่ bug ของหน้าจอ
- **`groupId` อาจแปลงเป็นชื่อไม่ได้** ถ้ากลุ่มถูกปิดภายหลัง ให้แสดง `กลุ่มรหัส …` แทน (`OperationViewDialog` ทำไว้แล้ว)
  ตอนนี้ยังไม่มีงานไหนเป็นแบบนี้

---

## 3. ใช้ใน `mui-next-gcc`

type, cache และ hook มีครบแล้ว ไม่ต้องเขียน `fetch` ใหม่:

| ของที่มี | อยู่ที่ |
|---|---|
| `EmployeeGroupItem` | `types/lookup.ts` |
| `useEmployeeGroups()` → `{ items, rows, status, error, reload }` | `lib/lookups/employee-group.ts` |
| `employeeGroupName(items, id)` → ชื่อ หรือ `null` ถ้าไม่พบ | `lib/lookups/employee-group.ts` |
| `useGroupMembers(groupId)` → ผู้รับในกลุ่ม | `lib/lookups/employee-group.ts` |

### 3.1 Drop-down กลุ่ม

```tsx
const groups = useEmployeeGroups();

<TextField
  select
  label="กลุ่ม"
  size="small"
  fullWidth
  value={groupId}
  onChange={(e) => { setGroupId(e.target.value); setOwnerId(''); }} // เปลี่ยนกลุ่ม = ล้างผู้รับ
  disabled={groups.status !== 'ready'}
  error={groups.status === 'error'}
  helperText={groups.error}
>
  <MenuItem value="">--- เลือกกลุ่ม ---</MenuItem>
  {groups.rows.map((row) =>
    row.kind === 'header' ? (
      <ListSubheader key={row.id}>{row.label}</ListSubheader> // กลุ่มหลักที่มีกลุ่มย่อย เลือกไม่ได้
    ) : (
      <MenuItem key={row.id} value={row.id} sx={row.child ? { pl: 4 } : undefined}>
        {row.label}
      </MenuItem>
    )
  )}
</TextField>
```

### 3.2 หน้าผู้ดูแลระบบ เมนู "กลุ่ม"

ใน `app/(portal)/admin/_data/master-data.ts` เมนูนี้ยังขึ้นว่า "ยังไม่มี API" ให้ระบุ API อ่านรายการเพิ่ม:

```ts
entity('group', 'กลุ่ม', 'Group', 'กลุ่มรับสายและกลุ่มโอนสาย ใช้จัดคิวและกำหนดสิทธิ์เป็นชุด',
  crud('กลุ่ม', 'GET /ListOfValues/GetEmployeeGroup')),
```

ถ้าจะทำหน้ารายการจริง ใช้ `useEmployeeGroups().rows` ได้เลย (กลุ่มหลักเป็นหัวข้อ กลุ่มย่อยอยู่ใต้)
และแสดงสมาชิกของกลุ่มที่เลือกด้วย `useGroupMembers(groupId)`

| ในเมนูนี้ | ทำได้ไหม |
|---|---|
| ดูกลุ่มที่เปิดใช้งาน แบบ 2 ชั้น | ได้ |
| ดูสมาชิกที่เปิดใช้งานของแต่ละกลุ่ม | ได้ (`GetEmployeeByGroup`) |
| ดูกลุ่มที่ปิดแล้ว และ `IsDefault` | ได้ ([GetGroup](Group.md)) |
| เพิ่ม / แก้ไข / ปิดกลุ่ม | ได้ ([Group.md](Group.md)) |
| ดูวันที่/ผู้แก้ไขกลุ่ม | ยังไม่มี API |
| กำหนดกลุ่มของพนักงานรายคน | ได้ (`groupIds` ของ [UpdateEmployee](UpdateEmployee.md) ข้อ 2.4) |

---

## 4. ข้อควรรู้

| เรื่อง | ผลกับ frontend |
|---|---|
| **ชื่อมีช่องว่างซ้อน** | ยุบก่อนแสดง (`employeeGroupName` และ `rows` ทำให้แล้ว) |
| **ชื่อกลุ่มย่อยมีชื่อกลุ่มหลักอยู่แล้ว** | เช่น "การคลัง… - Agent." แสดงชื่อเต็มได้เลย ไม่ต้องต่อชื่อกลุ่มหลักเพิ่ม |
| **ชื่อกลุ่มย่อยบางตัวไม่ตรงกับกลุ่มหลัก** | เช่น "คมนาคม-กลาโหม-พลังงาน - Agent." อยู่ใต้ "คมนาคม/กลาโหม/พลังงาน+EGAT/…" จับคู่ด้วย `refId` เท่านั้น ห้ามจับจากชื่อ |
| **Training มีกลุ่มย่อยตัวพิมพ์เล็ก** | "newcomer" และ "training" อยู่ใต้ "Training" เป็นคนละกลุ่มกัน เทียบด้วย `id` |
| **API ยังไม่ตรวจ `groupId`** | ตอนบันทึกงาน ค่าที่ส่งถูกเก็บตรง ๆ ไม่ตรวจว่ามีกลุ่มนี้จริง หรือผู้รับอยู่ในกลุ่มนี้ หน้าจอต้องส่งเฉพาะค่าจาก list |
| **รายการแทบไม่เปลี่ยน** | โหลดครั้งเดียวต่อการเปิดหน้า (`useLookup` cache ให้แล้ว) |

---

## 5. ทดสอบ

```http
GET http://localhost:5018/ListOfValues/GetEmployeeGroup
Authorization: Bearer <token>
```

ควรได้ 200 จำนวน 28 รายการ โดย 12 รายการมี `refId === id` ถ้าไม่ใส่ token ได้ 401
