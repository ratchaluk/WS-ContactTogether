# งาน Frontend: เรื่องผูกกับการรับสาย (`TblService.ContactId`)

สำหรับ: ทีม frontend (`mui-next-gcc`) · จาก: backend (`WS-ContactTogether`, PR #44 merge เข้า `main` แล้ว) · 15/12/2569

Backend เริ่มเก็บ "การรับสายที่เปิดเรื่อง" ไว้ที่ตัวเรื่องโดยตรง และคืนค่านี้ในทุก response ของเรื่อง
**โค้ดเดิมของ frontend ใช้ต่อได้โดยไม่ต้องแก้** เอกสารนี้บอกว่าควรแก้ไฟล์ไหนเพื่อใช้ข้อมูลใหม่ และอะไรไม่ต้องทำ

---

## สรุปงาน

| # | งาน | ไฟล์หลัก | ระดับ |
|---|---|---|---|
| 1 | copy เอกสาร API ฉบับใหม่ | `document/*.md` (รายชื่อข้อ 1) | ✅ ต้องทำ |
| 2 | เพิ่ม `contactId` / `contactDetail` ใน type | `types/service.ts` | ✅ ต้องทำ |
| 3 | หน้ารายละเอียดเรื่องแสดง "เบอร์ที่รับสาย" | `app/(portal)/services/[serviceId]/page.tsx` | 👍 ควรทำ |
| 4 | หน้าตรวจข้อมูล (Secret) เลิกบอกว่า "ยังไม่มีโค้ดเขียน" และเพิ่มกฎตรวจ | `lib/secret/rules.ts` | 👍 ควรทำ |
| 5 | ข้อความ 400 ของ `contactId` แบบใหม่ ("not a UUID") | `lib/service/client.ts` | – ทำก็ได้ |
| 6 | หน้ารับสาย: เน้นเรื่องที่เปิดจากสายนี้ในผลค้นหา | `app/(portal)/search/page.tsx` | – ทำก็ได้ |

ไม่ต้องทำ: ปุ่มเปลี่ยนสายที่ผูกกับเรื่อง (ข้อ 7)

---

## สิ่งที่ backend เปลี่ยน

| | ก่อน | ตอนนี้ (15 ธ.ค. 2569) |
|---|---|---|
| `AddNewService` request | `contactId` บังคับ ต้องมีใน `TblContact` ใส่ให้แค่การดำเนินการรายการแรก | เหมือนเดิม **และ**ต้องเป็น UUID แล้วเก็บลง `TblService.ContactId` ด้วย |
| `UpdateService` request | ไม่มี `contactId` | รับ `contactId` (ไม่บังคับ): ไม่ส่ง = คงเดิม, `""` = ล้าง, ค่าอื่นต้องมีใน `TblContact` และเป็น UUID |
| response ของเรื่อง | ไม่มี `contactId` | มี `contactId: string \| null` ใน `AddNewService`, `UpdateService`, `GetServiceById`, `GetInProcessServices`, `GetPendingServices`, `SearchService`, `Home/GetInboxServices`, `Home/GetProcessingServices` |
| `GetServiceById` | – | มี `contactDetail` (เบอร์/ที่อยู่ติดต่อของสายนั้น จาก `TblContact.ContactDetail`) เพิ่ม |
| `Admin/Secret/Service` | `contactId` เป็น `null` ทุกเรื่อง | มีค่าสำหรับเรื่องที่เปิดตั้งแต่ deploy ตัวนี้ (Guid ดิบ มีขีด ตัวพิมพ์เล็ก) |

**รูปแบบ id:** ทุก API ของเรื่องคืน `contactId` เป็นรูปแบบเดียวกับ `id` ของ `POST /Contact/AddNewContact`
(hex 32 ตัว ตัวพิมพ์ใหญ่ ไม่มีขีด เช่น `EF5355C696E24159BEADE68EFEEC442C`) จึงเทียบกับ `callId` ด้วย `===` ได้เลย
ยกเว้น `Admin/Secret/Service` ที่คืน Guid ตามที่เก็บ (`ef5355c6-96e2-...`) ให้เทียบด้วย `sameId` ใน `lib/secret/rules.ts`

**เรื่องเก่า:** เรื่องที่เปิดก่อน deploy ตัวนี้มี `contactId = null` ทั้งหมด (ยังไม่ได้ย้อนเติมจากการดำเนินการรายการแรก
ดูข้อ "ค้างที่ backend") ทุกจุดที่ใช้ค่านี้ต้องรับ `null` ได้

---

## วิเคราะห์ผลกระทบกับโค้ดปัจจุบัน

ตรวจโค้ด `mui-next-gcc` (branch `dev-session`, 10 ธ.ค.) แล้ว:

| จุด | ผล |
|---|---|
| หน้าเปิดเรื่อง `services/new/page.tsx` ส่ง `contactId: callId` | ✅ ใช้ต่อได้ `callId` มาจาก `AddNewContact` เป็น UUID เสมอ |
| หน้าแก้เรื่อง `buildUpdateBody` ใน `lib/service/client.ts` | ✅ ไม่กระทบ ส่งเฉพาะช่องที่เปลี่ยนจาก `UPDATE_ID_KEYS` และ `UpdateServiceRequest` ตัด `contactId` ออก (`Omit<…, 'contactId'>`) จึงไม่เคยส่ง = คงเดิม |
| `resolveOperationContact` ใน `lib/service/operations.ts` | ✅ ใช้ต่อได้ (สายที่กำลังรับ → งาน line 1 → งานล่าสุด) เรื่องใหม่มี line 1 = `contactId` ของเรื่องอยู่แล้ว |
| type ใน `types/service.ts` | ⚠️ ไม่มี field ใหม่ TypeScript ไม่ error แต่ใช้ค่าไม่ได้จนกว่าจะเพิ่ม (ข้อ 2) |
| `lib/secret/rules.ts` บรรทัด ~298 | ⚠️ หมายเหตุ "ยังไม่มีโค้ดเขียน — ว่างทุกเรื่อง" ไม่จริงแล้ว (ข้อ 4) |
| `toFieldErrors` ช่อง `contactId` | ✅ ข้อความใหม่ "not a UUID" ตกไปที่ "ไม่มีข้อมูลการรับสาย" ซึ่งยังพาผู้ใช้ไปทางที่ถูก (ข้อ 5 ปรับให้ตรงขึ้น) |

---

## 1. copy เอกสาร API

copy จาก `WS-ContactTogether/docs/` ไป `mui-next-gcc/document/` ทับของเดิม:

| ไฟล์ | เปลี่ยนอะไร |
|---|---|
| `AddNewService.md` | `contactId` เก็บที่เรื่อง ต้องเป็น UUID, response มี `contactId`, แถว 400 ของ `ContactId` (ดูหมายเหตุใต้ตาราง) |
| `AddNewContact.md` | API ไม่เปลี่ยน แต่สำเนาฝั่ง frontend ยังเป็นฉบับก่อน 1 ธ.ค. (ไม่มี `regionId`) copy ใหม่ไปด้วย |
| `UpdateService.md` | field `contactId` (ไม่ส่ง = คงเดิม, `""` = ล้าง) |
| `GetServiceById.md` | `contactId` + `contactDetail` ในตาราง mapping, ตัวอย่าง JSON และ type |
| `HomeServices.md` | `contactId` ในรายการของทั้งสองแท็บ |
| `SearchService.md` | `contactId` ในแต่ละแถว |
| `Secret.md` | `contactId` ของเรื่องมีค่าแล้ว (Guid ดิบ) |
| `frontend-service-contactid-tasks.md` | เอกสารนี้ |

**หมายเหตุ `AddNewService.md`:** `document/AddNewService.md` ฝั่ง frontend มีการแก้ค้างที่ยังไม่ commit (ฉบับปรับเอกสารจาก branch
`20261215` ของ backend ซึ่ง**ไม่ได้ merge**) ให้ทิ้งการแก้นั้น (`git checkout -- document/AddNewService.md`) แล้วใช้ฉบับนี้แทน

`GetInProcessServices.md` / `GetPendingServices.md` มีแค่ฝั่ง frontend (backend ไม่มีเอกสารนี้) ทั้งสองคืน `ServiceResponse`
ซึ่งตอนนี้มี `contactId` แล้ว ถ้าจะใช้ให้เพิ่มเองตามข้อ 2

## 2. type (`types/service.ts`)

```ts
export interface ServiceSearchRow {
  // ...
  contactId: string | null;      // TblService.ContactId รูปแบบ id ของ AddNewContact, null = เรื่องเก่า
}

export interface HomeServiceItem {
  // ...
  contactId: string | null;
}

export interface ServiceResponse {
  // ...
  contactId: string | null;
}

export interface ServiceDetailResponse {
  // ...
  contactId: string | null;
  contactDetail: string | null;  // เบอร์ของสายนั้น, null = ไม่มี contactId หรือ id ไม่ตรงกับ TblContact
}
```

- ประกาศเป็น `string | null` ไม่ใช่ optional: backend ที่ deploy แล้วส่ง field นี้ทุกครั้ง
  ถ้าต้องรันกับ backend ตัวเก่าระหว่างรอ deploy ให้อ่านด้วย `x.contactId ?? null`
- **อย่าเพิ่ม `contactId` ใน `UpdateServiceRequest`** (ยังคง `Omit` ไว้) ดูข้อ 7

## 3. หน้ารายละเอียดเรื่อง: แสดงเบอร์ที่รับสาย

`app/(portal)/services/[serviceId]/page.tsx` ในกลุ่มข้อมูลเรื่อง (ใกล้ "หัวข้อเรื่อง" / "ผู้รับผิดชอบ" บรรทัด ~289)

```tsx
<Field label="เบอร์ที่รับสาย" value={d.contactDetail ?? '-'} />
```

- `contactDetail` เป็นค่าที่บันทึกตอนรับสาย (`AddNewContact`) อาจไม่ใช่เบอร์ของผู้ติดต่อ (`account`) ที่แสดงอยู่แล้ว
  ถ้าผู้ใช้ต้องการเห็นทั้งสอง ให้ label ต่างกันชัด ๆ เช่น "เบอร์ที่โทรเข้า" กับ "เบอร์ผู้ติดต่อ"
- เรื่องเก่าเป็น `null` แสดง `-` (ไม่ต้องไปหาจากการดำเนินการรายการแรกแทน เว้นแต่ผู้ใช้ขอ)

## 4. หน้าตรวจข้อมูล (Secret)

`lib/secret/rules.ts`

1. แก้หมายเหตุของ field `contactId ของเรื่อง` (บรรทัด ~298) จาก "ยังไม่มีโค้ดเขียน — ว่างทุกเรื่อง สายดูที่การปฏิบัติงาน"
   เป็นประมาณ "เขียนตั้งแต่ 15 ธ.ค. 2569 เรื่องก่อนหน้าเป็นค่าว่าง"
2. เพิ่มกฎในฟังก์ชันที่สร้าง `notes` (ต่อจากกฎ `CONTACT_REQUIRED_FROM` บรรทัด ~193 ซึ่งมี `first` และ `created = day(s.created)` อยู่แล้ว):

```ts
/** AddNewService เก็บ TblService.ContactId ตั้งแต่ deploy PR #44 — แก้วันที่ให้ตรงวันที่ deploy จริง */
export const SERVICE_CONTACT_FROM = '2026-12-15';

if (created >= SERVICE_CONTACT_FROM) {
  if (!s.contactId) {
    notes.push('เรื่องไม่มีสาย (contactId ของเรื่อง) ทั้งที่สร้างหลังเริ่มเก็บ 15 ธ.ค. 2569');
  } else if (!d.contacts.some((c) => sameId(c.id, s.contactId))) {
    notes.push(`contactId ของเรื่องอ้างสายที่ไม่มีในระบบ (${s.contactId})`);
  } else if (first?.contactId && !sameId(first.contactId, s.contactId)) {
    // ไม่ใช่ความผิดเสมอ: UpdateService เปลี่ยนสายของเรื่องได้ แต่ไม่แก้งาน line 1
    notes.push('contactId ของเรื่องไม่ตรงกับงานลำดับที่ 1 (ถูกเปลี่ยนผ่าน UpdateService หรือบันทึกผิด)');
  }
}
```

- ใช้ `sameId` เสมอ เพราะ `Secret/Service` คืน Guid มีขีด ตัวพิมพ์เล็ก แต่ `TblContact.id` เป็น hex ตัวพิมพ์ใหญ่
- `SecretService` ใน `types/secret.ts` มี `contactId` อยู่แล้ว แก้แค่คอมเมนต์บรรทัด ~43 ("ยังไม่มีโค้ดไหนเขียน") ให้ตรงกับข้อ 1

## 5. ข้อความ 400 ของ `contactId`

`lib/service/client.ts` ใน `toFieldErrors` กรณี `name === 'contactId'` ข้อความ backend มีสามแบบ:

| ข้อความ backend | ความหมาย | ข้อความที่แนะนำ |
|---|---|---|
| `The ContactId field is required.` | ไม่ได้ส่ง / `""` | ไม่มีข้อมูลการรับสาย — กรุณาเริ่มจากหน้ารับสาย (เดิม) |
| `No row with Id '...'.` | ไม่มีใน `TblContact` (รวมถึงส่งตัวพิมพ์เล็กหรือมีขีด) | ไม่พบข้อมูลการรับสายในระบบ — กรุณาเริ่มจากหน้ารับสายแล้วลองใหม่ (เดิม) |
| `'...' is not a UUID, so it cannot be stored on TblService.` **ใหม่** | id ไม่ใช่ UUID | ใช้ข้อความเดียวกับ "ไม่พบข้อมูลการรับสาย" |

```ts
result[name] = has(/row with Id|not a UUID/i)
  ? 'ไม่พบข้อมูลการรับสายในระบบ — กรุณาเริ่มจากหน้ารับสายแล้วลองใหม่'
  : 'ไม่มีข้อมูลการรับสาย — กรุณาเริ่มจากหน้ารับสาย';
```

ในการใช้งานปกติไม่เกิด เพราะ `callId` มาจาก `AddNewContact` เสมอ

## 6. หน้ารับสาย → ค้นหา: เน้นเรื่องที่เปิดจากสายนี้ (ทำก็ได้)

`app/(portal)/search/page.tsx` มี id การรับสายที่บันทึกแล้วอยู่ (บรรทัด ~374) ผลค้นหาแต่ละแถวมี `contactId` แล้ว
แถวที่ `row.contactId === callId` คือเรื่องที่เพิ่งเปิดจากสายนี้ ใส่ chip "เปิดจากสายนี้" ได้
ช่วยกันเปิดเรื่องซ้ำเมื่อผู้ใช้กลับมาค้นหลังบันทึก

## 7. ออกแบบ: สิ่งที่ตั้งใจไม่ทำ

| เรื่อง | การตัดสินใจ | เหตุผล |
|---|---|---|
| เปลี่ยนสายที่ผูกกับเรื่องผ่าน `UpdateService` | **ยังไม่ทำหน้าจอ** ไม่ส่ง `contactId` จากหน้าแก้เรื่อง | ระบบเดิมไม่มีหน้าจอนี้ และ API ไม่แก้งาน line 1 ทำให้สองค่าไม่ตรงกัน ถ้าภายหลังต้องการ ค่อยเพิ่ม `contactId` ใน body เฉพาะตอนเลือกสายใหม่ |
| ใช้ `contactId` ของเรื่องเลือกสายให้การดำเนินการใหม่ | **คงลำดับเดิม** ของ `resolveOperationContact` | เรื่องใหม่มีค่าเท่ากับงาน line 1 อยู่แล้ว เรื่องเก่าเป็น `null` จึงไม่ได้อะไรเพิ่ม |
| ย้อนหาเบอร์ของเรื่องเก่าจากงาน line 1 ในหน้ารายละเอียด | **ไม่ทำ** รอ backend ตัดสินใจเรื่อง backfill | ถ้า backend เติมข้อมูลเก่า หน้าจอจะได้ค่าเองโดยไม่ต้องแก้ |
| สร้าง `TblContact` เองในหน้าเรื่อง | **ห้าม** (เหมือนเดิม) | รายงาน 05/06 นับแถว `TblContact` สร้างเองเงียบ ๆ = ยอดสายเกินจริง |

---

## แผนและลำดับงาน

| ลำดับ | งาน | รอ backend deploy? | ประมาณ |
|---|---|---|---|
| 1 | ข้อ 1 copy เอกสาร + commit (ทับ `AddNewService.md` ที่แก้ค้างอยู่) | ไม่ | 15 นาที |
| 2 | ข้อ 2 type | ไม่ (ค่าเป็น `undefined` กับ backend ตัวเก่า ใช้ `?? null`) | 15 นาที |
| 3 | ข้อ 3 หน้ารายละเอียด | ทดสอบได้หลัง deploy | 30 นาที |
| 4 | ข้อ 4 Secret | ทดสอบได้หลัง deploy | 1 ชม. |
| 5 | ข้อ 5, 6 | ไม่ | 30 นาที |

## ทดสอบ (หลัง backend deploy PR #44)

1. หน้ารับสาย → บันทึกสาย (`AddNewContact` ได้ `id` = X) → เปิดเรื่อง: response ของ `AddNewService` มี `contactId` = X
2. หน้ารายละเอียดเรื่องนั้น: "เบอร์ที่รับสาย" = เบอร์ที่กรอกในหน้ารับสาย
3. หน้าแรก (สองแท็บ) และหน้าค้นหา: แถวของเรื่องนั้นมี `contactId` = X (ดูใน DevTools)
4. แก้เรื่องนั้น (เปลี่ยนสรุป) แล้วบันทึก: `contactId` ยังเป็น X (หน้าแก้ไม่ส่ง field นี้)
5. เปิดเรื่องเก่า (ก่อน 15 ธ.ค.): "เบอร์ที่รับสาย" แสดง `-` ไม่ error
6. หน้าตรวจข้อมูล: เรื่องจากข้อ 1 ไม่มีหมายเหตุเรื่องสาย, เรื่องเก่าไม่ถูกเตือนว่าไม่มี `contactId`

## ค้างที่ backend (ไม่ต้องรอเพื่อเริ่มงานข้างบน)

- ยังไม่ได้ทดสอบ PR #44 ผ่าน HTTP กับ DB จริง (ลำดับอยู่ใน [handoff-2026-12-15.md](handoff-2026-12-15.md))
- ยังไม่ตัดสินใจว่าจะ backfill `TblService.ContactId` ของเรื่องเก่าจาก `TblActivity.ContactId` ของ line 1 หรือไม่
  ถ้าทำ เรื่องเก่าจะมี `contactId`/`contactDetail` ขึ้นเองในหน้าจอ และกฎในข้อ 4 ต้องเลื่อนวันที่หรือเลิกยกเว้นเรื่องเก่า
