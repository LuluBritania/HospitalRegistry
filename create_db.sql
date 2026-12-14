/* =====================================================================
   ІС «Електронна реєстратура» та моніторинг завантаженості
   муніципальних лікарень
   Скрипт створення бази даних (Microsoft SQL Server 2019+)
   Автор: Курцов Владислав, ІК-42
   ===================================================================== */

IF DB_ID(N'HospitalRegistry') IS NULL
    CREATE DATABASE HospitalRegistry;
GO
USE HospitalRegistry;
GO

/* ---------- 1. Довідники ---------- */

-- Лікарні
CREATE TABLE Hospitals (
    Id        INT IDENTITY(1,1) NOT NULL,
    Name      NVARCHAR(200)     NOT NULL,
    Address   NVARCHAR(300)     NOT NULL,
    District  NVARCHAR(100)     NOT NULL,
    Phone     NVARCHAR(20)      NOT NULL,
    CONSTRAINT PK_Hospitals PRIMARY KEY (Id),
    CONSTRAINT UQ_Hospitals_Name UNIQUE (Name)
);
GO

-- Відділення лікарень
CREATE TABLE Departments (
    Id         INT IDENTITY(1,1) NOT NULL,
    HospitalId INT               NOT NULL,
    Name       NVARCHAR(150)     NOT NULL,
    CONSTRAINT PK_Departments PRIMARY KEY (Id),
    CONSTRAINT FK_Departments_Hospitals FOREIGN KEY (HospitalId)
        REFERENCES Hospitals(Id) ON DELETE NO ACTION,
    CONSTRAINT UQ_Departments_Hospital_Name UNIQUE (HospitalId, Name)
);
GO

-- Спеціальності лікарів
CREATE TABLE Specialties (
    Id   INT IDENTITY(1,1) NOT NULL,
    Name NVARCHAR(100)     NOT NULL,
    CONSTRAINT PK_Specialties PRIMARY KEY (Id),
    CONSTRAINT UQ_Specialties_Name UNIQUE (Name)
);
GO

-- Статуси запису (фіксований довідник)
CREATE TABLE AppointmentStatuses (
    Id   TINYINT       NOT NULL,
    Name NVARCHAR(40)  NOT NULL,
    CONSTRAINT PK_AppointmentStatuses PRIMARY KEY (Id),
    CONSTRAINT UQ_AppointmentStatuses_Name UNIQUE (Name)
);
GO

/* ---------- 2. Основні таблиці ---------- */

-- Лікарі та їх графік роботи (Пн–Пт)
CREATE TABLE Doctors (
    Id           INT IDENTITY(1,1) NOT NULL,
    DepartmentId INT               NOT NULL,
    SpecialtyId  INT               NOT NULL,
    FullName     NVARCHAR(150)     NOT NULL,
    Room         NVARCHAR(20)      NULL,
    WorkStart    TIME(0)           NOT NULL,
    WorkEnd      TIME(0)           NOT NULL,
    SlotMinutes  INT               NOT NULL CONSTRAINT DF_Doctors_SlotMinutes DEFAULT (20),
    IsActive     BIT               NOT NULL CONSTRAINT DF_Doctors_IsActive DEFAULT (1),
    CONSTRAINT PK_Doctors PRIMARY KEY (Id),
    CONSTRAINT FK_Doctors_Departments FOREIGN KEY (DepartmentId)
        REFERENCES Departments(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Doctors_Specialties FOREIGN KEY (SpecialtyId)
        REFERENCES Specialties(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_Doctors_WorkTime CHECK (WorkEnd > WorkStart),
    CONSTRAINT CK_Doctors_SlotMinutes CHECK (SlotMinutes BETWEEN 10 AND 60)
);
GO
CREATE INDEX IX_Doctors_DepartmentId ON Doctors(DepartmentId);
CREATE INDEX IX_Doctors_SpecialtyId ON Doctors(SpecialtyId);
GO

-- Пацієнти (картотека)
CREATE TABLE Patients (
    Id        INT IDENTITY(1,1) NOT NULL,
    FullName  NVARCHAR(150)     NOT NULL,
    BirthDate DATE              NOT NULL,
    Phone     NVARCHAR(13)      NOT NULL,   -- формат +380XXXXXXXXX
    TaxId     NVARCHAR(10)      NULL,       -- РНОКПП (10 цифр)
    Email     NVARCHAR(150)     NULL,
    CreatedAt DATETIME2(0)      NOT NULL CONSTRAINT DF_Patients_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Patients PRIMARY KEY (Id),
    CONSTRAINT UQ_Patients_Phone UNIQUE (Phone),
    CONSTRAINT CK_Patients_Phone CHECK (Phone LIKE N'+380[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'),
    CONSTRAINT CK_Patients_TaxId CHECK (TaxId IS NULL OR TaxId LIKE N'[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]')
);
GO
CREATE INDEX IX_Patients_FullName ON Patients(FullName);
-- РНОКПП унікальний, але може бути не вказаний (картка створена реєстратором)
CREATE UNIQUE INDEX UX_Patients_TaxId ON Patients(TaxId) WHERE TaxId IS NOT NULL;
GO

-- Користувачі системи
CREATE TABLE Users (
    Id           INT IDENTITY(1,1) NOT NULL,
    Login        NVARCHAR(50)      NOT NULL,
    PasswordHash NVARCHAR(200)     NOT NULL,
    Role         NVARCHAR(20)      NOT NULL,
    PatientId    INT               NULL,   -- заповнюється для ролі Patient
    DoctorId     INT               NULL,   -- заповнюється для ролі Doctor
    HospitalId   INT               NULL,   -- заповнюється для ролі Registrar
    CONSTRAINT PK_Users PRIMARY KEY (Id),
    CONSTRAINT UQ_Users_Login UNIQUE (Login),
    CONSTRAINT CK_Users_Role CHECK (Role IN (N'Patient', N'Registrar', N'Doctor', N'Admin')),
    CONSTRAINT FK_Users_Patients FOREIGN KEY (PatientId) REFERENCES Patients(Id),
    CONSTRAINT FK_Users_Doctors FOREIGN KEY (DoctorId) REFERENCES Doctors(Id),
    CONSTRAINT FK_Users_Hospitals FOREIGN KEY (HospitalId) REFERENCES Hospitals(Id)
);
GO

-- Записи на прийом
CREATE TABLE Appointments (
    Id        INT IDENTITY(1,1) NOT NULL,
    PatientId INT               NOT NULL,
    DoctorId  INT               NOT NULL,
    StartTime DATETIME2(0)      NOT NULL,
    StatusId  TINYINT           NOT NULL CONSTRAINT DF_Appointments_StatusId DEFAULT (1),
    Reason    NVARCHAR(300)     NULL,
    Note      NVARCHAR(300)     NULL,   -- службова примітка (напр. «Лікар відсутній»)
    CreatedAt DATETIME2(0)      NOT NULL CONSTRAINT DF_Appointments_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Appointments PRIMARY KEY (Id),
    CONSTRAINT FK_Appointments_Patients FOREIGN KEY (PatientId)
        REFERENCES Patients(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Appointments_Doctors FOREIGN KEY (DoctorId)
        REFERENCES Doctors(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Appointments_Statuses FOREIGN KEY (StatusId)
        REFERENCES AppointmentStatuses(Id)
);
GO
-- Один активний запис на один слот лікаря (Заплановано, Виконано, Неявка)
CREATE UNIQUE INDEX UX_Appointments_Doctor_Slot
    ON Appointments(DoctorId, StartTime)
    WHERE StatusId IN (1, 2, 4);
CREATE INDEX IX_Appointments_PatientId ON Appointments(PatientId);
CREATE INDEX IX_Appointments_StartTime ON Appointments(StartTime) INCLUDE (DoctorId, StatusId);
GO

-- Періоди відсутності лікарів (лікарняний, відпустка, відрядження)
CREATE TABLE DoctorAbsences (
    Id       INT IDENTITY(1,1) NOT NULL,
    DoctorId INT               NOT NULL,
    DateFrom DATE              NOT NULL,
    DateTo   DATE              NOT NULL,
    Reason   NVARCHAR(30)      NOT NULL,   -- перелік причин задається в налаштуваннях застосунку
    SubstituteDoctorId INT     NULL,       -- лікар, що заміщує (необов'язково)
    CONSTRAINT PK_DoctorAbsences PRIMARY KEY (Id),
    CONSTRAINT FK_DoctorAbsences_Doctors FOREIGN KEY (DoctorId)
        REFERENCES Doctors(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_DoctorAbsences_Substitute FOREIGN KEY (SubstituteDoctorId)
        REFERENCES Doctors(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_DoctorAbsences_Dates CHECK (DateTo >= DateFrom),
    CONSTRAINT CK_DoctorAbsences_Substitute CHECK (SubstituteDoctorId IS NULL OR SubstituteDoctorId <> DoctorId)
);
GO
CREATE INDEX IX_DoctorAbsences_Doctor_Dates ON DoctorAbsences(DoctorId, DateFrom, DateTo);
GO

/* ---------- 3. Уявлення (views) ---------- */

-- Повний довідник лікарів
CREATE VIEW vw_DoctorDirectory AS
SELECT d.Id        AS DoctorId,
       d.FullName  AS Doctor,
       s.Name      AS Specialty,
       dep.Name    AS Department,
       h.Name      AS Hospital,
       h.District,
       d.Room,
       d.WorkStart,
       d.WorkEnd,
       d.SlotMinutes,
       d.IsActive
FROM Doctors d
JOIN Specialties s  ON s.Id = d.SpecialtyId
JOIN Departments dep ON dep.Id = d.DepartmentId
JOIN Hospitals h    ON h.Id = dep.HospitalId;
GO

-- Записи з усіма деталями (для розкладу лікаря та звітів)
CREATE VIEW vw_AppointmentDetails AS
SELECT a.Id,
       a.StartTime,
       st.Name     AS Status,
       a.StatusId,
       p.FullName  AS Patient,
       p.Phone     AS PatientPhone,
       d.FullName  AS Doctor,
       s.Name      AS Specialty,
       dep.Name    AS Department,
       h.Name      AS Hospital,
       a.Reason,
       a.Note
FROM Appointments a
JOIN AppointmentStatuses st ON st.Id = a.StatusId
JOIN Patients p    ON p.Id = a.PatientId
JOIN Doctors d     ON d.Id = a.DoctorId
JOIN Specialties s ON s.Id = d.SpecialtyId
JOIN Departments dep ON dep.Id = d.DepartmentId
JOIN Hospitals h   ON h.Id = dep.HospitalId;
GO

-- Статистика неявок по пацієнтах
CREATE VIEW vw_PatientNoShows AS
SELECT p.Id AS PatientId,
       p.FullName,
       p.Phone,
       COUNT(a.Id) AS TotalAppointments,
       SUM(CASE WHEN a.StatusId = 4 THEN 1 ELSE 0 END) AS NoShows
FROM Patients p
LEFT JOIN Appointments a ON a.PatientId = p.Id
GROUP BY p.Id, p.FullName, p.Phone;
GO

/* ---------- 4. Початкові дані довідників ---------- */

INSERT INTO AppointmentStatuses (Id, Name) VALUES
    (1, N'Заплановано'),
    (2, N'Виконано'),
    (3, N'Скасовано'),
    (4, N'Неявка'),
    (5, N'Потребує перенесення');

INSERT INTO Specialties (Name) VALUES
    (N'Терапевт'), (N'Хірург'), (N'Педіатр'), (N'Кардіолог'),
    (N'Невролог'), (N'Офтальмолог'), (N'Отоларинголог'), (N'Ендокринолог');
GO
