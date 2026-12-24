    /*
    patch-role-permission.sql
    เติม TblPage / TblRolePage ที่นำเข้าจากระบบเก่า (23 ธ.ค. 2569) ให้ตรงกับสิทธิ์ที่ตกลงกันไว้
    และตั้งสถานะ "ทำซ้ำ" เป็นประเภทยกเลิก สำหรับ POST /Services/CancelServices
    ดูเหตุผลและตารางเทียบใน docs/plan-role-permission.md ข้อ 2-3 และ 6

    สถานะ: ทดสอบบน LocalDB แล้ว (24 ธ.ค. 2569) ยังไม่ได้รันบน DB จริง ให้ทีมตรวจสคริปต์ก่อนรัน

    สิ่งที่สคริปต์ทำ (ทั้งหมดอยู่ใน transaction เดียว)
        1. เพิ่มหน้า CancelCase (ยกเลิกเคส) และ Secret (ตรวจข้อมูล) ถ้ายังไม่มี PageFileName นั้น
        2. เพิ่มสิทธิ์ (TblRolePage) ที่ยังขาด ถ้า role นั้นยังไม่มีแถวของหน้านั้น
        ไม่แก้แถวที่มีอยู่แล้ว: flag ที่นำเข้ามาคงเดิมทุกแถว
        3. ลบแถว role + หน้า ที่ซ้ำ โดยเก็บแถวแรกไว้ (ตอนตรวจพบที่เดียว คือ Manager / Broadcast ซึ่ง flag เหมือนกันทั้ง 2 แถว)
        4. แก้ IsType ของสถานะ "ทำซ้ำ" จาก OPEN เป็น CANCEL (ทางที่ 2 ที่เลือกเมื่อ 24 ธ.ค.)
        ถ้าไม่ทำข้อนี้ CancelServices จะตอบ 409 และไม่ยกเลิกเรื่องใดเลย
        5. แสดงตาราง role x หน้า หลังแก้ ไว้ตรวจ

    รันซ้ำได้: รอบแรกได้ 2 / 28 / 1 / 1 แถว รอบสองต้องได้ 0 ทุกข้อ

    ก่อนรัน: ใส่ @By เป็น TblEmployee.Id ของคนที่รัน (ใช้เป็น CreatedBy / UpdatedBy)
    เวลา Created / Updated ใช้ SYSDATETIME() ของเครื่อง DB ซึ่งต้องตั้งเป็นเวลาไทย เหมือนข้อมูลอื่นในระบบ
    */
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @By  nvarchar(100) = N'2E5E77DDA0A84D6CAC6C25B6920D628A';                 -- <<< ใส่ TblEmployee.Id ของผู้รัน
    DECLARE @Now datetime2(0)  = SYSDATETIME();

    IF NOT EXISTS (SELECT 1 FROM TblEmployee WHERE Id = @By AND IsEnable = N'T')
        THROW 50001, N'ตั้งค่า @By เป็น TblEmployee.Id ของผู้รัน (พนักงานที่เปิดใช้งานอยู่) ก่อน', 1;

    BEGIN TRANSACTION;

    /* ── 1. หน้าใหม่ ──────────────────────────────────────────────────────────────
    CancelCase: เมนู "ยกเลิกเคส ( Cancel )" ของระบบเก่า (Share/admin_V1.Master, id trCancel)
                ไม่อยู่ในข้อมูลที่นำเข้า
    Secret    : หน้าตรวจข้อมูลของระบบใหม่ (GET /Admin/Secret/Services, Contacts, Service) ระบบเก่าไม่มี
                เปิดให้เฉพาะ System Admin เพราะแสดงข้อมูลผู้ติดต่อทั้งหมด รวมเบอร์โทร */
    DECLARE @Pages TABLE (
        PageFileName nvarchar(255) NOT NULL,
        PageNameTh   nvarchar(200) NOT NULL,
        PageNameEn   nvarchar(200) NOT NULL,
        ControlId    nvarchar(50)  NOT NULL,
        PageAdmin    nvarchar(10)  NOT NULL);

    INSERT @Pages (PageFileName, PageNameTh, PageNameEn, ControlId, PageAdmin) VALUES
        (N'CancelCase', N'ยกเลิกเคส',  N'Cancel Case', N'trCancel', N'T'),
        (N'Secret',     N'ตรวจข้อมูล', N'Secret',      N'trSecret', N'T');

    INSERT TblPage (Id, PageNameTh, PageNameEn, PageFileName, ControlId, PageAdmin, IsEnable,
                    Created, CreatedBy, Updated, UpdatedBy)
    SELECT REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''),
        p.PageNameTh, p.PageNameEn, p.PageFileName, p.ControlId, p.PageAdmin, N'T',
        @Now, @By, @Now, @By
    FROM @Pages p
    WHERE NOT EXISTS (SELECT 1 FROM TblPage x WHERE x.PageFileName = p.PageFileName);

    PRINT CONCAT(N'1. เพิ่มหน้า: ', @@ROWCOUNT, N' แถว');

    /* ── 2. สิทธิ์ที่ขาด ──────────────────────────────────────────────────────────
    ลำดับ flag: Open, Insert, Update, Delete, Search, Download, Print, Admin
    ระยะแรก backend ตรวจแค่ IsOpen (และ Insert/Update/Delete ของเมนูย่อยผู้ดูแลระบบ)
    flag อื่นเก็บไว้ให้ frontend ใช้ซ่อนปุ่ม และใช้ในระยะต่อไป */
    DECLARE @Rights TABLE (
        RoleNameEn   nvarchar(200) NOT NULL,
        PageFileName nvarchar(255) NOT NULL,
        IsOpen nvarchar(10) NOT NULL, IsInsert nvarchar(10) NOT NULL, IsUpdate nvarchar(10) NOT NULL,
        IsDelete nvarchar(10) NOT NULL, IsSearch nvarchar(10) NOT NULL, IsDownload nvarchar(10) NOT NULL,
        IsPrint nvarchar(10) NOT NULL, IsAdmin nvarchar(10) NOT NULL);

    INSERT @Rights VALUES
        --                                     Open  Ins   Upd   Del   Srch  Down  Prnt  Adm
        -- 2.1 ยกเลิกเคส: ตามที่ตกลง 23 ธ.ค. (ไม่ให้ Supervisor / Chief)
        --     ระบบเก่าแสดงปุ่มบันทึกของหน้านี้เมื่อ IsInsert = T (Admin/CancelCase.aspx buttonControl)
        (N'System Admin',    N'CancelCase', N'T', N'T', N'T', N'F', N'F', N'F', N'F', N'F'),
        (N'Super User',      N'CancelCase', N'T', N'T', N'T', N'F', N'F', N'F', N'F', N'F'),
        (N'QA',              N'CancelCase', N'T', N'T', N'T', N'F', N'F', N'F', N'F', N'F'),
        (N'Quality Service', N'CancelCase', N'T', N'T', N'T', N'F', N'F', N'F', N'F', N'F'),

        -- 2.2 ตรวจข้อมูล: เฉพาะ System Admin
        (N'System Admin',    N'Secret',     N'T', N'F', N'F', N'F', N'T', N'F', N'F', N'F'),

        -- 2.3 รายงาน: รูปให้ Sup และตกลงให้ Super User ได้ทุกแท็บ แต่ข้อมูลที่นำเข้าไม่มีแถว Report
        (N'Super User',      N'Report',     N'T', N'F', N'F', N'F', N'T', N'T', N'T', N'F'),
        (N'Supervisor',      N'Report',     N'T', N'F', N'F', N'F', N'T', N'T', N'T', N'F'),

        -- 2.4 QA: ไม่มีแถวเลย (ผู้ใช้ 6 คน) ใช้ flag ชุดเดียวกับ Quality Service (ยืนยันแล้ว 24 ธ.ค.)
        (N'QA',              N'Home',       N'T', N'T', N'T', N'T', N'T', N'T', N'T', N'F'),
        (N'QA',              N'Calls',      N'T', N'F', N'T', N'F', N'T', N'T', N'F', N'T'),
        (N'QA',              N'Search',     N'T', N'F', N'F', N'F', N'T', N'T', N'F', N'T'),
        (N'QA',              N'Account',    N'T', N'F', N'T', N'F', N'T', N'T', N'F', N'T'),
        (N'QA',              N'Service',    N'T', N'F', N'T', N'F', N'T', N'T', N'F', N'T'),
        (N'QA',              N'Activity',   N'T', N'F', N'T', N'F', N'T', N'T', N'F', N'T'),
        (N'QA',              N'Report',     N'T', N'F', N'F', N'F', N'F', N'T', N'T', N'F'),

        -- 2.5 Reporter (ทีมรายงาน): มีแค่ Home และ Report เติม 4 แท็บที่รูปกำหนด ใช้ flag เดียวกับ Quality Service
        (N'Reporter',        N'Calls',      N'T', N'F', N'T', N'F', N'T', N'T', N'F', N'T'),
        (N'Reporter',        N'Search',     N'T', N'F', N'F', N'F', N'T', N'T', N'F', N'T'),
        (N'Reporter',        N'Account',    N'T', N'F', N'T', N'F', N'T', N'T', N'F', N'T'),
        (N'Reporter',        N'Service',    N'T', N'F', N'T', N'F', N'T', N'T', N'F', N'T'),

        -- 2.6 Supervisor - OTO: ไม่มีแถวเลย นับเป็น Sup (24 ธ.ค.) ใช้ flag ชุดเดียวกับ Supervisor รวม Report ในข้อ 2.3
        --     ไม่ได้ยกเลิกเคส เหมือน Supervisor
        (N'Supervisor - OTO', N'Home',      N'T', N'T', N'T', N'T', N'T', N'T', N'T', N'F'),
        (N'Supervisor - OTO', N'Calls',     N'T', N'T', N'T', N'F', N'T', N'T', N'F', N'F'),
        (N'Supervisor - OTO', N'Search',    N'T', N'F', N'F', N'F', N'T', N'F', N'F', N'F'),
        (N'Supervisor - OTO', N'Account',   N'T', N'T', N'T', N'F', N'T', N'T', N'F', N'F'),
        (N'Supervisor - OTO', N'Service',   N'T', N'T', N'T', N'F', N'T', N'T', N'F', N'T'),
        (N'Supervisor - OTO', N'Activity',  N'T', N'T', N'T', N'F', N'T', N'T', N'F', N'F'),
        (N'Supervisor - OTO', N'Report',    N'T', N'F', N'F', N'F', N'T', N'T', N'T', N'F'),
        (N'Supervisor - OTO', N'Admin',     N'T', N'F', N'F', N'F', N'F', N'F', N'F', N'F'),
        (N'Supervisor - OTO', N'Broadcast', N'T', N'T', N'T', N'T', N'T', N'F', N'F', N'T'),
        (N'Supervisor - OTO', N'Session',   N'T', N'T', N'F', N'T', N'T', N'F', N'F', N'T');

    -- ทุกแถวต้องจับคู่ได้ role เดียว และหน้าเดียว ไม่อย่างนั้นยกเลิกทั้งหมด
    IF EXISTS (SELECT 1 FROM @Rights x
            WHERE (SELECT COUNT(*) FROM TblRole r WHERE r.NameEn = x.RoleNameEn AND r.IsEnable = N'T') <> 1
                OR (SELECT COUNT(*) FROM TblPage p WHERE p.PageFileName = x.PageFileName AND p.IsEnable = N'T') <> 1)
        THROW 50002, N'มี role (NameEn) หรือหน้า (PageFileName) ที่หาไม่เจอ ซ้ำ หรือปิดใช้งานอยู่ ไม่ได้แก้อะไร', 1;

    INSERT TblRolePage (Id, RoleId, PageId, IsInsert, IsUpdate, IsDelete, IsSearch, IsDownload, IsPrint,
                        IsOpen, IsAdmin, IsEnable, Created, CreatedBy, Updated, UpdatedBy)
    SELECT REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''),
        r.Id, p.Id, x.IsInsert, x.IsUpdate, x.IsDelete, x.IsSearch, x.IsDownload, x.IsPrint,
        x.IsOpen, x.IsAdmin, N'T', @Now, @By, @Now, @By
    FROM @Rights x
    JOIN TblRole r ON r.NameEn = x.RoleNameEn AND r.IsEnable = N'T'
    JOIN TblPage p ON p.PageFileName = x.PageFileName AND p.IsEnable = N'T'
    WHERE NOT EXISTS (SELECT 1 FROM TblRolePage rp WHERE rp.RoleId = r.Id AND rp.PageId = p.Id);

    PRINT CONCAT(N'2. เพิ่มสิทธิ์: ', @@ROWCOUNT, N' แถว');

    /* ── 3. ลบแถวซ้ำ (role + หน้า เดียวกัน) เก็บแถวที่สร้างก่อน ──────────────────
    ตอนตรวจ 23 ธ.ค. พบคู่เดียว: Manager / Broadcast
    (464342660B524D88AA4F156B23C64AA2, A52A3F720C014D0FB1E0DE8DC052DD0A) flag เหมือนกันทั้งสองแถว */
    WITH d AS (
        SELECT Id, ROW_NUMBER() OVER (PARTITION BY RoleId, PageId ORDER BY Created, Id) AS rn
        FROM TblRolePage)
    DELETE FROM d WHERE rn > 1;

    PRINT CONCAT(N'3. ลบแถวซ้ำ: ', @@ROWCOUNT, N' แถว');

    /* ── 4. สถานะ "ทำซ้ำ" เป็นประเภทยกเลิก ─────────────────────────────────────────
    "ทำซ้ำ" (SERVICE) อยู่ใต้สถานะหลัก "ยกเลิก" แต่มี IsType = OPEN ระบบใหม่จึงยังนับเรื่องที่ยกเลิกแล้วเป็นเรื่องเปิด
    หลังแก้: เรื่องเก่า 15 เรื่องที่เป็นสถานะนี้ (ปี 2557-2563) จะถูกนับว่าปิดแล้ว
    Admin API แก้ IsType ไม่ได้ จึงต้องแก้ด้วย SQL */
    UPDATE TblStatus
    SET IsType = N'CANCEL',
        Updated = CONVERT(nvarchar(27), CAST(SYSDATETIME() AS datetime2(7)), 121),   -- รูปแบบเดิมของคอลัมน์นี้
        UpdatedBy = @By
    WHERE Id = N'ED219C0783D7F81CC6B4E2466A678480' AND StatusType = N'SERVICE' AND IsType = N'OPEN';

    PRINT CONCAT(N'4. แก้สถานะทำซ้ำ: ', @@ROWCOUNT, N' แถว');

    -- ไม่บังคับ: เติมวันปิดให้ 15 เรื่องเก่าข้างบน ด้วยเวลาแก้ไขล่าสุดของเรื่อง (ตอนนี้วันปิดว่างทุกเรื่อง)
    -- UPDATE TblService SET Date_Closed = Updated
    -- WHERE Status_ID = N'ED219C0783D7F81CC6B4E2466A678480' AND Date_Closed IS NULL;

    COMMIT TRANSACTION;

    /* ── 5. ตรวจผล: แท็บ + ยกเลิกเคส ของ role ที่มีผู้ใช้หรือมีในรูป ──────────────
    คาดว่า (ดู plan ข้อ 3)
        System Admin, Super User           : 7 แท็บ + CancelCase
        Supervisor, Supervisor - OTO, Chief: 7 แท็บ
        QA, Quality Service                : 6 แท็บ (ไม่มี Admin) + CancelCase
        Reporter                           : 6 แท็บ
        Agent                              : 5 แท็บ */
    SELECT r.NameEn AS RoleName,
        MAX(CASE WHEN p.PageFileName = N'Home'       THEN rp.IsOpen END) AS Home,
        MAX(CASE WHEN p.PageFileName = N'Calls'      THEN rp.IsOpen END) AS Calls,
        MAX(CASE WHEN p.PageFileName = N'Search'     THEN rp.IsOpen END) AS Search,
        MAX(CASE WHEN p.PageFileName = N'Account'    THEN rp.IsOpen END) AS Account,
        MAX(CASE WHEN p.PageFileName = N'Service'    THEN rp.IsOpen END) AS Service,
        MAX(CASE WHEN p.PageFileName = N'Report'     THEN rp.IsOpen END) AS Report,
        MAX(CASE WHEN p.PageFileName = N'Admin'      THEN rp.IsOpen END) AS Admin,
        MAX(CASE WHEN p.PageFileName = N'CancelCase' THEN rp.IsOpen END) AS CancelCase,
        MAX(CASE WHEN p.PageFileName = N'Secret'     THEN rp.IsOpen END) AS Secret,
        COUNT(rp.Id) AS RowsTotal,
        (SELECT COUNT(*) FROM TblEmployee e WHERE e.RoleId = r.Id AND e.IsEnable = N'T') AS EnabledEmployees
    FROM TblRole r
    LEFT JOIN TblRolePage rp ON rp.RoleId = r.Id AND rp.IsEnable = N'T'
    LEFT JOIN TblPage p ON p.Id = rp.PageId
    GROUP BY r.Id, r.NameEn
    ORDER BY EnabledEmployees DESC, r.NameEn;
