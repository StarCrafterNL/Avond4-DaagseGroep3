import { createRoot } from 'react-dom/client';
import SchoolDashboard from './components/SchoolDashboard';

const mountNode = document.getElementById('school-dashboard-root');
if (mountNode) {
  const schoolNaam = mountNode.dataset.schoolNaam || '';
  createRoot(mountNode).render(<SchoolDashboard schoolNaam={schoolNaam} />);
}