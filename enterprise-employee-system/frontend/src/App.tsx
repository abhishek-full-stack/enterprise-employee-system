import { useEffect, useState } from 'react'
import { filterEmployees, getEmployees } from './services/employees'
import type { Employee } from './services/employees'
import './App.css'

export default function App() {
  const [employees, setEmployees] = useState<Employee[]>([])
  const [search, setSearch] = useState('')
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [requestId, setRequestId] = useState(0)

  useEffect(() => {
    const controller = new AbortController()

    getEmployees(controller.signal)
      .then(data => {
        if (!controller.signal.aborted) {
          setEmployees(data)
          setError('')
        }
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setError('Unable to load employees. Check the API and try again.')
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false)
        }
      })

    return () => controller.abort()
  }, [requestId])

  function refresh() {
    setLoading(true)
    setError('')
    setRequestId(value => value + 1)
  }

  const filteredEmployees = filterEmployees(employees, search)

  return (
    <main className="directory">
      <header className="directory-header">
        <div>
          <h1>Employee directory</h1>
          <p>Browse employees by name, email or department.</p>
        </div>
        <button disabled={loading} onClick={refresh}>Refresh</button>
      </header>

      <label className="search-field">
        Search employees
        <input
          type="search"
          placeholder="Name, email or department"
          value={search}
          onChange={event => setSearch(event.target.value)}
        />
      </label>

      {loading ? (
        <p role="status">Loading employees...</p>
      ) : error ? (
        <div className="error-message" role="alert">
          <p>{error}</p>
          <button onClick={refresh}>Try again</button>
        </div>
      ) : filteredEmployees.length === 0 ? (
        <p role="status">{employees.length ? 'No matching employees.' : 'No employees found.'}</p>
      ) : (
        <>
          <p className="result-count" role="status">
            Showing {filteredEmployees.length} of {employees.length} employees
          </p>
          <div className="table-container" role="region" aria-label="Employee results" tabIndex={0}>
            <table aria-label="Employees">
              <thead>
                <tr>
                  <th>Name</th>
                  <th>Email</th>
                  <th>Department</th>
                  <th>Date joined</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {filteredEmployees.map(employee => (
                  <tr key={employee.id}>
                    <td>{employee.firstName} {employee.lastName}</td>
                    <td>{employee.email}</td>
                    <td>{employee.department}</td>
                    <td>{employee.dateOfJoining.slice(0, 10)}</td>
                    <td>
                      <span className={employee.isActive ? 'status active' : 'status inactive'}>
                        {employee.isActive ? 'Active' : 'Inactive'}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </main>
  )
}
