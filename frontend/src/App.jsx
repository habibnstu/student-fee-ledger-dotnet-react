import { Routes, Route } from 'react-router-dom';
import Layout from './components/Layout.jsx';
import Home from './pages/Home.jsx';
import NotFound from './pages/NotFound.jsx';
import Setup from './pages/Setup.jsx';
import Admission from './pages/Admission.jsx';
import StudentList from './pages/StudentList.jsx';
import StudentDetails from './pages/StudentDetails.jsx';
import Report from './pages/Report.jsx';
import DueReport from './pages/DueReport.jsx';

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Home />} />
        <Route path="setup" element={<Setup />} />
        <Route path="admission" element={<Admission />} />
        <Route path="students" element={<StudentList />} />
        <Route path="students/:studentId" element={<StudentDetails />} />
        <Route path="report" element={<Report />} />
        <Route path="dues" element={<DueReport />} />
        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  );
}
