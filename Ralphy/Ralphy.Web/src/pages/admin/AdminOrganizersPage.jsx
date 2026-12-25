import { useCallback, useEffect, useState } from 'react'
import AdminLayout from '../../components/admin/AdminLayout'
import api from '../../api/axios'
import toast from 'react-hot-toast'

const URL = '/tournaments/admin/organizers'

const messageOf = (err) =>
  err.response?.data?.errors?.[0]?.message ??
  err.response?.data?.message ??
  'Something went wrong'

function Input({ label, hint, ...input }) {
  return (
    <label className="block">
      <span className="block text-xs font-medium text-slate-300 mb-1.5">
        {label}
      </span>
      <input
        {...input}
        className="w-full px-3 py-2.5 bg-slate-800 border border-slate-700
                   rounded-lg text-white placeholder-slate-500 text-sm
                   focus:outline-none focus:ring-2 focus:ring-blue-500
                   disabled:opacity-60 transition"
      />
      {hint && <span className="block text-xs text-slate-500 mt-1">{hint}</span>}
    </label>
  )
}

/** Adds an organizer, or edits the one given. */
function OrganizerModal({ organizer, onClose, onSaved }) {
  const [form, setForm] = useState({
    name: organizer?.name ?? '',
    email: organizer?.email ?? '',
    password: '',
  })
  const [saving, setSaving] = useState(false)
  const set = (field) => (e) => setForm({ ...form, [field]: e.target.value })

  const handleSubmit = async (e) => {
    e.preventDefault()
    setSaving(true)
    try {
      if (organizer) {
        await api.put(`${URL}/${organizer.id}`, {
          name: form.name,
          isActive: organizer.isActive,
          newPassword: form.password || null,
        })
      } else {
        await api.post(URL, form)
      }
      toast.success(organizer ? 'Organizer saved' : 'Organizer added')
      onSaved()
      onClose()
    } catch (err) {
      toast.error(messageOf(err))
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="fixed inset-0 bg-black/70 z-50 flex items-center
                    justify-center p-4">
      <form
        onSubmit={handleSubmit}
        className="bg-slate-900 border border-slate-700 rounded-xl w-full
                   max-w-md px-6 py-5 space-y-4"
      >
        <h2 className="text-white font-semibold">
          {organizer ? 'Edit organizer' : 'Add organizer'}
        </h2>
        <Input label="Name" value={form.name} onChange={set('name')} required />
        <Input
          label="Email" type="email" value={form.email} onChange={set('email')}
          required disabled={Boolean(organizer)}
        />
        <Input
          label={organizer ? 'New password' : 'Password'}
          type="password" autoComplete="new-password" minLength={10}
          value={form.password} onChange={set('password')} required={!organizer}
          hint={organizer
            ? 'Leave empty to keep the current one. A new one signs them out.'
            : 'At least 10 characters. They can change it after signing in.'}
        />
        <div className="flex gap-3 pt-2">
          <button
            type="button" onClick={onClose}
            className="flex-1 px-4 py-2.5 bg-slate-800 hover:bg-slate-700
                       text-slate-300 text-sm font-medium rounded-lg
                       transition-colors"
          >
            Cancel
          </button>
          <button
            type="submit" disabled={saving}
            className="flex-1 px-4 py-2.5 bg-blue-600 hover:bg-blue-700
                       disabled:bg-blue-800 text-white text-sm font-semibold
                       rounded-lg transition-colors"
          >
            {saving ? 'Saving...' : 'Save'}
          </button>
        </div>
      </form>
    </div>
  )
}

export default function AdminOrganizersPage() {
  const [organizers, setOrganizers] = useState(null)
  const [editing, setEditing] = useState(null) // an organizer, or 'new'

  const load = useCallback(async () => {
    try {
      const res = await api.get(URL)
      setOrganizers(res.data.data ?? [])
    } catch {
      toast.error('Failed to load organizers')
      setOrganizers([])
    }
  }, [])

  useEffect(() => { load() }, [load])

  const toggleActive = async (organizer) => {
    try {
      await api.put(`${URL}/${organizer.id}`, {
        name: organizer.name,
        isActive: !organizer.isActive,
        newPassword: null,
      })
      load()
    } catch (err) {
      toast.error(messageOf(err))
    }
  }

  return (
    <AdminLayout>
      <div className="max-w-4xl mx-auto">
        <div className="flex items-end justify-between gap-4 mb-8">
          <div>
            <h1 className="text-2xl font-bold text-white">Organizers</h1>
            <p className="text-slate-400 text-sm mt-1">
              People who can create tournaments on the tournament site.
            </p>
          </div>
          <button
            onClick={() => setEditing('new')}
            className="shrink-0 px-4 py-2 bg-blue-600 hover:bg-blue-700
                       text-white text-sm font-semibold rounded-lg
                       transition-colors"
          >
            Add organizer
          </button>
        </div>

        <div className="bg-slate-900 border border-slate-800 rounded-xl
                        divide-y divide-slate-800">
          {organizers === null && (
            <p className="p-5 text-slate-500 text-sm">Loading...</p>
          )}
          {organizers?.length === 0 && (
            <p className="p-5 text-slate-500 text-sm">No organizers yet.</p>
          )}
          {organizers?.map((organizer) => (
            <div key={organizer.id}
                 className="flex flex-wrap items-center gap-3 px-5 py-4">
              <div className="flex-1 min-w-0">
                <p className="text-white text-sm font-medium truncate">
                  {organizer.name}
                  {!organizer.isActive && (
                    <span className="ml-2 text-xs text-slate-400">Turned off</span>
                  )}
                </p>
                <p className="text-slate-400 text-xs truncate mt-0.5">
                  {organizer.email}
                </p>
              </div>
              <button
                onClick={() => setEditing(organizer)}
                className="px-3 py-1.5 text-sm text-slate-300 bg-slate-800
                           hover:bg-slate-700 rounded-lg transition-colors"
              >
                Edit
              </button>
              <button
                onClick={() => toggleActive(organizer)}
                className="px-3 py-1.5 text-sm text-slate-300 bg-slate-800
                           hover:bg-slate-700 rounded-lg transition-colors"
              >
                {organizer.isActive ? 'Turn off' : 'Turn on'}
              </button>
            </div>
          ))}
        </div>
      </div>

      {editing && (
        <OrganizerModal
          organizer={editing === 'new' ? null : editing}
          onClose={() => setEditing(null)}
          onSaved={load}
        />
      )}
    </AdminLayout>
  )
}
