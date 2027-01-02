# Candidate PDF Review Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Сохранять найденные PDF-публикации отдельно от архива, открывать их в WPF-просмотрщике и фиксировать факт ручного просмотра без ложного повышения юридического статуса.

**Architecture:** Windows Infrastructure получает отдельное хранилище версий PDF-кандидатов с GUID-путями и SQLite-метаданными. Сервис проверки сохраняет точные скачанные байты и рассчитывает SHA-256; WPF показывает происхождение и открывает постраничный PDF-просмотрщик. Отметка просмотра append-only и не меняет статус официальности или допуска к расчётам.

**Tech Stack:** C# / .NET 10, WPF, SQLite, существующие PDFium/PDFtoImage и Tesseract/PdfPig пакеты.

**Spec:** `docs/superpowers/specs/2027-01-02-candidate-pdf-review-design.md`

## Global Constraints

- Рабочая ветка — `work`; `main` не изменять.
- Оригинальные документы в архиве неизменяемы.
- HTTP fallback остаётся явно незащищённым и требует ручной проверки.
- Просмотр и SHA-256 не доказывают юридическую силу, актуальность или применимость.
- Нельзя автоматически создавать документ/редакцию или переносить PDF-кандидат в архив оригиналов.
- Повторные загрузки не перезаписывают предыдущие версии.
- OCR-проверку на реальных сканах отложить до полной сборки приложения.

## Review Focus

- Прерывание записи/отмена загрузки не должно оставлять файл, который выглядит завершённым артефактом.
- Повреждённый или подменённый файл должен обнаруживаться повторной проверкой длины/SHA-256 до просмотра.
- Ошибка PDFium/рендеринга не должна удалять артефакт или блокировать доступ к его метаданным.
- Повторная загрузка того же кандидата должна сохранять историю и не перезаписывать старый PDF.
- HTTP-кандидат не должен получать статус подтверждённого оригинала после отметки «просмотрено».

---

### Task 1: Модель и хранилище версий PDF-кандидатов

**Files:**
- Create: Core domain model and storage contract for candidate artifacts.
- Modify: `WindowsStoragePaths.cs`.
- Create: Windows candidate PDF file storage.
- Modify: SQLite migration registry and schema.
- Test: Core and Infrastructure tests.

**Interfaces:**
- Candidate artifact metadata: artifact ID, candidate ID, created UTC, safe stored path, original file name, media type, length, SHA-256, source URI, transport.
- Storage operations: save a new candidate artifact, open it read-only, verify integrity; never overwrite an existing artifact.
- SQLite repository: append artifact metadata and retrieve versions by candidate ID.

- [ ] Write tests for append-only versions, safe GUID path, byte length/SHA-256, missing file and altered file.
- [ ] Run targeted tests and verify expected failures.
- [ ] Implement the domain contract and Windows file storage.
- [ ] Add SQLite migration v10 and repository.
- [ ] Run Core.Tests and Infrastructure.Tests.
- [ ] Commit Task 1.

### Task 2: Сохранять байты в процессе проверки содержимого

**Files:**
- Modify: `DocumentUpdateContentCheckService.cs`.
- Modify: Windows composition root.
- Test: Core service tests and Infrastructure storage tests.

**Interfaces:**
- Check result exposes the persisted candidate artifact ID when download and storage succeed.
- Download stream is consumed once and saved while calculating the exact SHA-256; declared content length is checked against persisted bytes.
- Failed/cancelled/incomplete downloads do not produce a completed artifact or successful check record.

- [ ] Add failing tests for artifact persistence, length mismatch and storage failure.
- [ ] Verify RED.
- [ ] Implement stream-to-candidate-storage flow and result linkage.
- [ ] Verify GREEN with full Core.Tests and Infrastructure.Tests.
- [ ] Commit Task 2.

### Task 3: Фиксация ручного просмотра

**Files:**
- Create: Core review record and repository contract.
- Create: SQLite review repository and migration v11.
- Modify: `WindowsApplicationServices.cs`.
- Test: Core and Infrastructure tests.

**Interfaces:**
- Append-only review record: review ID, artifact ID, reviewed UTC, user note, outcome `ContentInspected`.
- Read review history by artifact ID.
- No method updates source verification status or creates an archived original.

- [ ] Add failing tests for append-only history, UTC normalization, note validation and HTTP non-promotion.
- [ ] Verify RED.
- [ ] Implement record, migration and repository.
- [ ] Verify GREEN with Core.Tests and Infrastructure.Tests.
- [ ] Commit Task 3.

### Task 4: WPF PDF viewer and provenance panel

**Files:**
- Create: PDF page rendering service in Windows Infrastructure using existing PDFium/PDFtoImage dependency.
- Create: `CandidatePdfViewerWindow.xaml` and code-behind/view model.
- Modify: `MainWindow.xaml`, `MainWindowViewModel.cs`, `WindowsApplicationServices.cs`.
- Test: Infrastructure rendering tests and relevant view-model tests where available.

**Interfaces:**
- Viewer receives artifact ID, opens only through candidate storage, verifies integrity before rendering, renders pages on demand, and disposes streams/images correctly.
- Main workspace exposes «Открыть PDF», candidate provenance, SHA-256/length, transport warning, «Содержимое просмотрено» and note entry.
- History lets the user reopen a prior artifact version.

- [ ] Add tests for invalid PDF, missing artifact and integrity mismatch.
- [ ] Verify RED.
- [ ] Implement page rendering and WPF navigation (previous/next page, page count, zoom/fit).
- [ ] Wire provenance and review history to the main workspace.
- [ ] Verify GREEN with Core.Tests and Infrastructure.Tests; build WPF project.
- [ ] Commit Task 4.

### Task 5: Документация и итоговая проверка

**Files:**
- Modify: `docs/PROJECT_PLAN.md`.
- Modify: `docs/CHANGELOG.md`.

- [ ] Document candidate storage, viewer, manual review semantics and legal-status boundaries.
- [ ] Run the complete test suite and build `NormativProekt.sln`.
- [ ] Review the diff for accidental changes to archive originals, TLS policy or legal-status transitions.
- [ ] Commit documentation.

## Self-review

- Every spec requirement is assigned to Tasks 1–5.
- The archive remains separate and unchanged; candidate versions are append-only.
- HTTP manual-review warning remains independent from the user's content-inspected mark.
- PDF viewer is read-only and cannot create or promote an archive record.
