import { createRoot } from 'react-dom/client';

import { Toaster } from 'sonner';

import { measure } from './analytics';
import { readCard } from './card';
import { PostOffice } from './PostOffice';

import './new-year.css';

const root = document.getElementById('root');
if (!root) throw new Error('Missing application root');
const card = readCard(location.hash);
if (card) measure('receive', card.design);
if (!card) measure(location.hash.startsWith('#card=') ? 'invalid' : 'enter');
createRoot(root).render(
  <>
    <PostOffice />
    <Toaster theme="light" position="top-center" />
  </>,
);
