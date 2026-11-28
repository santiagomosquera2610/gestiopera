import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Pencil, Power, Plus, RefreshCw, Users, X } from 'lucide-react'
import AppLayout from '../components/AppLayout'
import { EmptyState, Feedback, Pagination, Panel, SectionHeading, usePagination } from '../components/ui'
import { changeEmployeeRole, changeEmployeeStatus, createEmployee, getEmployees, updateEmployee } from '../api'
import { useAuthStore } from '../authStore'
import type { EmployeeResponse } from '../types'

/** Valores iniciales del formulario de nuevo empleado (rol cajero por defecto). */
const emptyForm = { email: '', fullName: '', password: '', role: 'CASHIER' }

/** Letras de cualquier idioma (tildes y ñ incluidas) separadas por un espacio; misma regla que valida la API. */
const NAME_PATTERN = /^\p{L}+(?: \p{L}+)*$/u
/** Mientras se escribe, descarta números y símbolos y evita espacios dobles, para que el nombre solo tenga letras. */
const onlyLetters = (value: string) => value.replace(/[^\p{L} ]/gu, '').replace(/ {2,}/g, ' ').replace(/^ /, '')
/** Mensaje de error del nombre, o null si es válido (2 a 80 caracteres, solo letras y espacios). */
function nameError(value: string) {
  const name = value.trim()
  if (name.length < 2) return 'Escribe el nombre (mínimo 2 letras).'
  if (name.length > 80 || !NAME_PATTERN.test(name)) return 'El nombre solo puede tener letras y espacios, sin números ni símbolos.'
  return null
}

/**
 * Gestión de empleados (solo OWNER/ADMINISTRATOR): crear accesos, cambiar rol y activar/desactivar.
 * El OWNER puede crear y editar cualquier rol; el ADMINISTRATOR solo crea y gestiona cajeros.
 * Nadie puede editarse a sí mismo. Desactivar o reactivar pide confirmación en un modal.
 */
export default function EmployeesPage() {
  const client = useQueryClient()
  const currentUserId = useAuthStore(state => state.auth?.user.id)
  const isOwner = useAuthStore(state => state.auth?.user.roles.includes('OWNER') ?? false)
  /** Indica si el usuario actual puede editar a `user`: no a sí mismo, y si no es OWNER solo a cajeros. */
  const canEdit = (user: EmployeeResponse) => user.id !== currentUserId && (isOwner || user.roles.every(value => value === 'CASHIER'))
  const query = useQuery({ queryKey: ['employees'], queryFn: getEmployees })
  const employeesPage = usePagination(query.data ?? [], 10)
  const [form, setForm] = useState(emptyForm)
  const [error, setError] = useState<string | null>(null)
  const [pendingStatus, setPendingStatus] = useState<EmployeeResponse | null>(null)
  const [editing, setEditing] = useState<EmployeeResponse | null>(null)
  // Puede editar el perfil: el propio, o el de un cajero; los administradores y propietarios solo los edita el propietario.
  const canEditProfile = (user: EmployeeResponse) => user.id === currentUserId || isOwner || user.roles.every(value => value === 'CASHIER')
  // Mutaciones para crear empleado, cambiar rol y cambiar estado; todas recargan la lista al terminar.
  const create = useMutation({ mutationFn: () => createEmployee(form.email, form.fullName, form.password, form.role), onSuccess: async () => { setForm(emptyForm); setError(null); await client.invalidateQueries({ queryKey: ['employees'] }) }, onError: reason => setError(reason instanceof Error ? reason.message : 'No se pudo crear el empleado.') })
  const role = useMutation({ mutationFn: ({ id, value }: { id: string; value: string }) => changeEmployeeRole(id, value), onSuccess: async () => { setError(null); await client.invalidateQueries({ queryKey: ['employees'] }) }, onError: reason => setError(reason instanceof Error ? reason.message : 'No se pudo cambiar el rol.') })
  const status = useMutation({ mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) => changeEmployeeStatus(id, isActive), onSuccess: async () => { setError(null); setPendingStatus(null); await client.invalidateQueries({ queryKey: ['employees'] }) }, onError: reason => setError(reason instanceof Error ? reason.message : 'No se pudo cambiar el estado del empleado.') })

  return <AppLayout eyebrow="ADMINISTRACIÓN" title="Empleados" actions={<button className="secondary-button" onClick={() => void query.refetch()}><RefreshCw size={16} />Actualizar</button>}>
    <section className="content users-content">
      <Panel><SectionHeading eyebrow="NUEVO ACCESO" title="Crear empleado" icon={<Plus size={21} />} />{error && <Feedback kind="error">{error}</Feedback>}<div className="employee-form"><label>Nombre<input value={form.fullName} maxLength={80} placeholder="Solo letras" onChange={e => setForm({ ...form, fullName: onlyLetters(e.target.value) })} /></label><label>Correo<input type="email" value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} /></label><label>Contraseña<input type="password" value={form.password} onChange={e => setForm({ ...form, password: e.target.value })} /></label><label>Rol<select value={form.role} onChange={e => setForm({ ...form, role: e.target.value })}><option value="CASHIER">Cajero</option>{isOwner && <><option value="ADMINISTRATOR">Administrador</option><option value="OWNER">Propietario</option></>}</select></label></div>{!isOwner && <p className="field-hint">Como administrador puedes crear y gestionar cajeros. Los administradores y propietarios los gestiona el propietario.</p>}<button className="primary-button" disabled={create.isPending} onClick={() => { const problem = nameError(form.fullName); if (problem) { setError(problem); return } create.mutate() }}><Plus size={16} />{create.isPending ? 'Creando...' : 'Crear empleado'}</button></Panel>
      <Panel><SectionHeading eyebrow="PERSONAL DEL NEGOCIO" title="Usuarios" icon={<Users size={21} />} />{query.isLoading ? <EmptyState>Cargando empleados...</EmptyState> : query.isError ? <Feedback kind="error">No se pudieron cargar los empleados.</Feedback> : !query.data?.length ? <EmptyState>No hay empleados registrados.</EmptyState> : <div className="movement-list">{employeesPage.pageItems.map(user => <div className="movement-row employee-row" key={user.id}><div><strong>{user.fullName}</strong><span className="muted">{user.email}</span></div><select value={user.roles[0] ?? 'CASHIER'} onChange={e => role.mutate({ id: user.id, value: e.target.value })} disabled={role.isPending || !canEdit(user)}><option value="CASHIER">Cajero</option>{(isOwner || user.roles[0] !== 'CASHIER') && <><option value="ADMINISTRATOR">Administrador</option><option value="OWNER">Propietario</option></>}</select><span className={user.isActive ? 'stock-ok' : 'stock-critical'}>{user.isActive ? 'Activo' : 'Inactivo'}</span><span className="employee-actions"><button className="icon-button" title="Editar perfil" aria-label={`Editar perfil de ${user.fullName}`} disabled={!canEditProfile(user)} onClick={() => setEditing(user)}><Pencil size={16} /></button><button className={user.isActive ? 'icon-button danger-icon' : 'icon-button'} title={user.isActive ? 'Desactivar usuario' : 'Reactivar usuario'} disabled={!canEdit(user) || status.isPending} onClick={() => setPendingStatus(user)}><Power size={16} /></button></span></div>)}</div>}<Pagination {...employeesPage} label="empleados" /></Panel>
    </section>
    {editing && <EditModal user={editing} isSelf={editing.id === currentUserId} onClose={() => setEditing(null)} onSaved={async () => { setEditing(null); await client.invalidateQueries({ queryKey: ['employees'] }) }} />}
    {pendingStatus && <StatusModal user={pendingStatus} pending={status.isPending} onCancel={() => setPendingStatus(null)} onConfirm={() => status.mutate({ id: pendingStatus.id, isActive: !pendingStatus.isActive })} />}
  </AppLayout>
}

/** Modal de confirmación para desactivar o reactivar el acceso de un empleado. */
function StatusModal({ user, pending, onCancel, onConfirm }: { user: EmployeeResponse; pending: boolean; onCancel: () => void; onConfirm: () => void }) {
  const activate = !user.isActive
  return <div className="modal-backdrop"><section className="modal inventory-modal" role="dialog" aria-modal="true" aria-labelledby="status-title"><SectionHeading eyebrow={activate ? 'REACTIVAR USUARIO' : 'DESACTIVAR USUARIO'} title={user.fullName} action={<button className="icon-button" onClick={onCancel} title="Cerrar"><X size={17} /></button>} /><p className="muted">{activate ? 'El usuario podrá iniciar sesión nuevamente.' : 'El usuario no podrá iniciar sesión, pero conservará su historial.'}</p><div className="modal-actions"><button className="secondary-button" onClick={onCancel}>Cancelar</button><button className={activate ? 'primary-button' : 'danger-button'} disabled={pending} onClick={onConfirm}>{pending ? 'Guardando...' : activate ? 'Reactivar usuario' : 'Desactivar usuario'}</button></div></section></div>
}
/**
 * Modal para editar un perfil: nombre (solo letras), correo y una nueva contraseña opcional (se pide dos veces).
 * Si se cambia la contraseña, la API cierra las sesiones abiertas de ese empleado.
 */
function EditModal({ user, isSelf, onClose, onSaved }: { user: EmployeeResponse; isSelf: boolean; onClose: () => void; onSaved: () => Promise<void> }) {
  const [fullName, setFullName] = useState(user.fullName)
  const [email, setEmail] = useState(user.email)
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [error, setError] = useState<string | null>(null)
  const save = useMutation({
    mutationFn: () => updateEmployee(user.id, { fullName: fullName.trim(), email: email.trim(), newPassword: password ? password : null }),
    onSuccess: onSaved,
    onError: reason => setError(reason instanceof Error ? reason.message : 'No se pudo guardar el perfil.')
  })
  /** Valida en pantalla antes de enviar: nombre, correo y que las dos contraseñas coincidan. */
  function submit() {
    const problem = nameError(fullName) ?? (!email.includes('@') ? 'Escribe un correo válido.' : null) ?? (password !== confirm ? 'Las contraseñas no coinciden.' : null)
    if (problem) { setError(problem); return }
    setError(null); save.mutate()
  }
  return <div className="modal-backdrop"><section className="modal inventory-modal" role="dialog" aria-modal="true" aria-labelledby="edit-title">
    <SectionHeading eyebrow="EDITAR PERFIL" title={user.fullName} action={<button className="modal-close" onClick={onClose} title="Cerrar" aria-label="Cerrar"><X size={20} strokeWidth={2.5} /></button>} />
    <div className="form-stack compact">
      <label>Nombre<input value={fullName} maxLength={80} placeholder="Solo letras" onChange={e => setFullName(onlyLetters(e.target.value))} /></label>
      <label>Correo<input type="email" value={email} onChange={e => setEmail(e.target.value)} /></label>
      <label>Nueva contraseña<input type="password" value={password} autoComplete="new-password" placeholder="Déjala vacía para no cambiarla" onChange={e => setPassword(e.target.value)} /></label>
      {password && <label>Repite la nueva contraseña<input type="password" value={confirm} autoComplete="new-password" onChange={e => setConfirm(e.target.value)} /></label>}
      {password && <p className="field-hint">Mínimo 10 caracteres, con mayúscula, minúscula, número y un símbolo.{isSelf ? ' Tendrás que iniciar sesión de nuevo.' : ' Se cerrarán las sesiones abiertas de este empleado.'}</p>}
      {error && <Feedback kind="error">{error}</Feedback>}
    </div>
    <div className="modal-actions"><button className="secondary-button" onClick={onClose} disabled={save.isPending}>Cancelar</button><button className="primary-button" onClick={submit} disabled={save.isPending}>{save.isPending ? 'Guardando...' : 'Guardar cambios'}</button></div>
  </section></div>
}
