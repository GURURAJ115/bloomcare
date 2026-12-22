import { useEffect, useState } from 'react';
import { Camera, CheckCircle2, FileText, Sparkles, Trash2 } from 'lucide-react';
import { api, compressImage, resolvePhotoUrl } from '../../lib/api';
import type { PrescriptionDto } from '../../types';

export function PrescriptionsPage({
  onRefresh,
  onToast,
}: {
  onRefresh: () => Promise<void>;
  onToast: (msg: string) => void;
}) {
  const [list, setList] = useState<PrescriptionDto[]>([]);
  const [doctorName, setDoctorName] = useState('');
  const [rxDate, setRxDate] = useState(new Date().toISOString().slice(0, 10));
  const [notes, setNotes] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = async () => {
    setList(await api.get<PrescriptionDto[]>('/api/prescriptions'));
  };

  useEffect(() => {
    load();
  }, []);

  const handleFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    if (f.type.startsWith('image/')) {
      const c = await compressImage(f, 1400, 0.85);
      setFile(c);
      setPreview(URL.createObjectURL(c));
    } else {
      setFile(f);
      setPreview(null);
    }
  };

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!doctorName.trim() && !notes.trim() && !file) {
      onToast('Add doctor name, notes, or upload a prescription image.');
      return;
    }
    setBusy(true);
    try {
      const form = new FormData();
      form.append('doctorName', doctorName || 'Doctor Visit');
      form.append('prescriptionDate', rxDate);
      form.append('notes', notes);
      if (file) form.append('file', file);

      const saved = await api.postForm<PrescriptionDto>('/api/prescriptions', form);
      onToast(
        saved.analysisSource === 'gemini'
          ? `Prescription saved & ${saved.extractedMeds.length} draft item(s) extracted for review!`
          : 'Prescription saved to database!'
      );
      setDoctorName('');
      setNotes('');
      setFile(null);
      setPreview(null);
      await load();
    } finally {
      setBusy(false);
    }
  };

  const confirmImport = async (id: number) => {
    const res = await api.post<{ message: string }>(`/api/prescriptions/${id}/confirm-meds`);
    onToast(res.message);
    await Promise.all([load(), onRefresh()]);
  };

  const remove = async (id: number) => {
    await api.delete(`/api/prescriptions/${id}`);
    await load();
    onToast('Prescription removed.');
  };

  return (
    <div className="space-y-4">
      <div className="duo-card p-5">
        <h1 className="font-display text-2xl font-bold text-ink flex items-center gap-2">
          <FileText className="w-6 h-6 text-terracotta-500" />
          Doctor Prescriptions & Plan Storage
        </h1>
        <p className="text-xs font-semibold text-muted mt-1">
          Stored securely per user in PostgreSQL + Cloudinary. When Gemini AI is enabled, uploading a prescription photo drafts medicines & dietary advice for <strong>your review</strong> before adding to reminders (AI never prescribes on its own).
        </p>
      </div>

      <div className="grid md:grid-cols-2 gap-4">
        <form onSubmit={submit} className="duo-card p-5 space-y-3 h-fit">
          <h2 className="font-display font-bold text-ink text-base">Upload New Prescription</h2>

          <div className="grid grid-cols-2 gap-2.5">
            <div>
              <label className="block text-xs font-bold text-muted mb-1">Doctor / Clinic Name</label>
              <input
                value={doctorName}
                onChange={(e) => setDoctorName(e.target.value)}
                placeholder="e.g., Dr. Kavya (Gynecologist)"
                className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
              />
            </div>
            <div>
              <label className="block text-xs font-bold text-muted mb-1">Visit Date</label>
              <input
                type="date"
                value={rxDate}
                onChange={(e) => setRxDate(e.target.value)}
                className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
              />
            </div>
          </div>

          <label className="block cursor-pointer">
            <div className="rounded-2xl border-2 border-dashed border-sage-400 bg-sage-50/70 p-4 text-center">
              {preview ? (
                <img src={preview} alt="Prescription preview" className="max-h-48 mx-auto rounded-xl object-contain" />
              ) : (
                <div className="flex flex-col items-center gap-1 text-sage-700">
                  <Camera className="w-6 h-6" />
                  <span className="font-bold text-xs">{file ? file.name : 'Upload prescription photo / scan'}</span>
                </div>
              )}
            </div>
            <input type="file" accept="image/*,application/pdf" className="hidden" onChange={handleFile} />
          </label>

          <textarea
            rows={3}
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            placeholder="Notes or dietary instructions from doctor (e.g., Vitamin D weekly, high fiber, iron after lunch, cream at night)"
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
          />

          <button type="submit" disabled={busy} className="btn-duo-terra w-full py-2.5 text-sm">
            <Sparkles className="w-4 h-4" />
            {busy ? 'Saving & Reading...' : 'Save Prescription'}
          </button>
        </form>

        <div className="space-y-3">
          {list.length === 0 ? (
            <div className="duo-card p-6 text-center text-sm font-semibold text-muted">
              No prescriptions saved yet. Upload one to keep doctor instructions & food advice connected to AI suggestions!
            </div>
          ) : (
            list.map((rx) => (
              <div key={rx.id} className="duo-card p-4 space-y-2.5">
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <div className="font-display font-bold text-ink">{rx.doctorName}</div>
                    <div className="text-[11px] font-bold text-muted">
                      {rx.prescriptionDate} · {rx.analysisSource === 'gemini' ? 'Gemini Draft Extracted ✨' : 'Manual Record'}
                    </div>
                  </div>
                  <button onClick={() => remove(rx.id)} className="text-muted hover:text-blush-600 p-1">
                    <Trash2 className="w-4 h-4" />
                  </button>
                </div>

                {rx.fileUrl && !rx.fileUrl.endsWith('.pdf') && (
                  <img
                    src={resolvePhotoUrl(rx.fileUrl) || undefined}
                    alt="Prescription"
                    className="w-full max-h-48 object-contain bg-cream rounded-xl border border-[#EDE4D8]"
                  />
                )}

                {rx.notes && <p className="text-xs font-semibold text-ink">{rx.notes}</p>}

                {rx.dietaryAdvice && (
                  <div className="text-xs font-bold text-sage-700 bg-sage-50 rounded-xl px-3 py-2">
                    🍽️ Dietary Guidance: {rx.dietaryAdvice}
                  </div>
                )}

                {rx.extractedMeds.length > 0 && (
                  <div className="space-y-1.5 pt-1">
                    <div className="text-[10px] font-extrabold uppercase text-muted">Draft Medicines Extracted</div>
                    {rx.extractedMeds.map((m, i) => (
                      <div key={i} className="text-xs bg-cream rounded-xl px-3 py-2 border border-[#EDE4D8]">
                        <span className="font-bold text-ink">{m.name}</span> ({m.itemType}, {m.scheduledTime}) — {m.instructions}
                      </div>
                    ))}
                    {rx.medsImported ? (
                      <div className="text-xs font-bold text-sage-700 flex items-center gap-1 pt-1">
                        <CheckCircle2 className="w-4 h-4" /> Added to daily reminders
                      </div>
                    ) : (
                      <button onClick={() => confirmImport(rx.id)} className="btn-duo-sage w-full text-xs py-2 mt-1">
                        Confirm & Add Draft Meds to Reminders
                      </button>
                    )}
                  </div>
                )}
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
}
