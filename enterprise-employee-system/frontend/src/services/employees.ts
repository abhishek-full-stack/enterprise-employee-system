export interface Employee {
  id: number
  firstName: string
  lastName: string
  email: string
  department: string
  dateOfJoining: string
  isActive: boolean
}

export async function getEmployees(signal?: AbortSignal): Promise<Employee[]> {
  const response = await fetch('/api/employees', { signal })

  if (!response.ok) {
    throw new Error('Unable to load employees. Please try again.')
  }

  return response.json()
}

export function filterEmployees(employees: Employee[], search: string): Employee[] {
  const query = search.trim().toLowerCase()

  return employees.filter(employee =>
    [employee.firstName + ' ' + employee.lastName, employee.email, employee.department]
      .some(value => value.toLowerCase().includes(query)),
  )
}
