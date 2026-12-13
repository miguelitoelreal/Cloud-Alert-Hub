import { initializeApp, getApps, getApp } from "firebase/app";
import { getAuth } from "firebase/auth";
import { getFirestore } from "firebase/firestore";

const firebaseConfig = {
  apiKey: import.meta.env.VITE_FIREBASE_API_KEY ?? "AIzaSyCBFTdwj4IZNvtLvSvJ370weZ_Gcycx8iE",
  authDomain: import.meta.env.VITE_FIREBASE_AUTH_DOMAIN ?? "cloud-alert-e9636.firebaseapp.com",
  databaseURL: import.meta.env.VITE_FIREBASE_DATABASE_URL ?? "https://cloud-alert-e9636-default-rtdb.firebaseio.com",
  projectId: import.meta.env.VITE_FIREBASE_PROJECT_ID ?? "cloud-alert-e9636",
  storageBucket: import.meta.env.VITE_FIREBASE_STORAGE_BUCKET ?? "cloud-alert-e9636.firebasestorage.app",
  messagingSenderId: import.meta.env.VITE_FIREBASE_MESSAGING_SENDER_ID ?? "137787829249",
  appId: import.meta.env.VITE_FIREBASE_APP_ID ?? "1:137787829249:web:74d5cce8f5e1f602686400",
};

export const firebaseApp = getApps().length > 0 ? getApp() : initializeApp(firebaseConfig);
export const firebaseAuth = getAuth(firebaseApp);
export const firestoreDb = getFirestore(firebaseApp);
