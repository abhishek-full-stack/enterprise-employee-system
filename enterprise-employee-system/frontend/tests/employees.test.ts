import assert from 'node:assert/strict'
import { test } from 'node:test'
import { filterEmployees, getEmployees } from '../src/services/employees.ts'

const employees = [
  { id: 1, firstName: 'Asha', lastName: 'Mehta', email: 'asha@example.test', department: 'Engineering', dateOfJoining: '2025-03-10', isActive: true },
  { id: 2, firstName: 'Ravi', lastName: 'Shah', email: 'ravi@example.test', department: 'Finance', dateOfJoining: '2024-09-12', isActive: false },
]

test('matches name, email and department without case sensitivity', () => {
  assert.deepEqual(filterEmployees(employees, ' ASHA MEHTA '), [employees[0]])
  assert.deepEqual(filterEmployees(employees, 'RAVI@EXAMPLE'), [employees[1]])
  assert.deepEqual(filterEmployees(employees, 'engineering'), [employees[0]])
})

test('empty query returns all employees; missing match returns none', () => {
  assert.deepEqual(filterEmployees(employees, '  '), employees)
  assert.deepEqual(filterEmployees(employees, 'Operations'), [])
})

test('loads the employee collection from the API', async context => {
  const fetchMock = context.mock.method(globalThis, 'fetch', async () =>
    new Response(JSON.stringify(employees), { status: 200 }),
  )
  const controller = new AbortController()

  assert.deepEqual(await getEmployees(controller.signal), employees)
  assert.deepEqual(fetchMock.mock.calls[0].arguments, ['/api/employees', { signal: controller.signal }])
})

test('rejects a failed API response', async context => {
  context.mock.method(globalThis, 'fetch', async () => new Response('', { status: 503 }))
  await assert.rejects(getEmployees(), /Unable to load employees/)
})
