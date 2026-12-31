import { createRoot } from 'react-dom/client';

import dayjs from 'dayjs';

import { track } from './analytics';
import { App } from './App';
import { getCountdown } from './countdown';

import './styles.css';

const root = document.getElementById('root');
if (!root) throw new Error('Missing root element');

void track('countdown_viewed', { year: getCountdown(dayjs().valueOf()).year });
createRoot(root).render(<App />);
