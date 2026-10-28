using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>Banco de ejercicios del reto. Añade los tuyos aquí (la primera opción es la correcta; se barajan solas).</summary>
    public static class ChallengeQuestions
    {
        public struct Question
        {
            public string text;
            public string[] options; // options[0] es la correcta
        }

        static readonly Question[] pool =
        {
            Q("¿Cuánto es <b>1011</b> (binario) en decimal?", "11", "9", "13", "10"),
            Q("Si <b>x = 5</b> y luego <b>x = x * 2 + 1</b>, ¿cuánto vale x?", "11", "12", "15", "10"),
            Q("¿Qué estructura de datos sigue el principio <b>LIFO</b>?", "Pila", "Cola", "Árbol", "Grafo"),
            Q("Complejidad de la <b>búsqueda binaria</b> en un arreglo ordenado:", "O(log n)", "O(n)", "O(n²)", "O(1)"),
            Q("¿Cuál es el resultado de <b>true AND (false OR true)</b>?", "true", "false", "null", "Error"),
            Q("En la sucesión <b>2, 6, 12, 20, 30, …</b> ¿qué número sigue?", "42", "40", "36", "44"),
            Q("¿Cuánto es <b>2^10</b>?", "1024", "1000", "512", "2048"),
            Q("¿Qué número <b>hexadecimal</b> equivale a 255?", "FF", "EE", "F0", "100"),
            Q("Si una función se llama a sí misma, se dice que es…", "Recursiva", "Iterativa", "Estática", "Anónima"),
            Q("¿Qué valor tiene <b>17 % 5</b>?", "2", "3", "1", "5"),
            Q("Las tres puertas lógicas básicas son AND, OR y…", "NOT", "XOR", "NAND", "IF"),
            Q("¿Cuál es el siguiente número <b>primo</b> después de 13?", "17", "15", "19", "21"),
            Q("¿Qué protocolo se usa para páginas web <b>seguras</b>?", "HTTPS", "FTP", "SMTP", "HTTP"),
            Q("En un arreglo de 10 elementos que empieza en 0, ¿cuál es el último índice?", "9", "10", "11", "1"),
            Q("¿Cuántos <b>bits</b> tiene un byte?", "8", "4", "16", "10"),
            Q("Un <b>for</b> va de i = 0 mientras i < 5 (i++). ¿Cuántas veces se repite?", "5", "4", "6", "Infinitas"),
            Q("¿Qué estructura de datos sigue el principio <b>FIFO</b>?", "Cola", "Pila", "Árbol", "Tabla hash"),
            Q("El golem tiene 1000 de vida y recibe el 30% del daño con escudo. Si le haces 50, ¿cuánto pierde?", "15", "30", "35", "50"),
            Q("¿Cuánto es <b>101 + 011</b> en binario?", "1000", "110", "1001", "111"),
            Q("Si una lista tiene 8 elementos ordenados, ¿cuántas comparaciones hace como máximo la búsqueda binaria?", "4", "3", "8", "2"),
        };

        // Categoría Erudito: un poco más difíciles
        static readonly Question[] medium =
        {
            Q("¿Qué imprime: <b>for i in range(1, 4): s += i</b> si s empieza en 0?", "6", "10", "3", "4"),
            Q("¿Cuánto es <b>0x1F</b> en decimal?", "31", "15", "32", "16"),
            Q("Un árbol binario <b>completo</b> de altura 3 (raíz = nivel 0) tiene como máximo…", "15 nodos", "8 nodos", "7 nodos", "16 nodos"),
            Q("¿Cuál es la complejidad de recorrer una matriz de n × n?", "O(n²)", "O(n)", "O(log n)", "O(2^n)"),
            Q("En SQL, ¿qué cláusula filtra <b>grupos</b> después de un GROUP BY?", "HAVING", "WHERE", "ORDER BY", "LIMIT"),
            Q("¿Qué valor tiene <b>!(true && false) || false</b>?", "true", "false", "null", "Error"),
            Q("¿Cuántos elementos hay en <b>[x*2 for x in range(5) if x % 2 == 0]</b>?", "3", "5", "2", "4"),
            Q("¿Qué capa del modelo OSI se encarga del <b>enrutamiento</b>?", "Red", "Enlace", "Transporte", "Aplicación"),
            Q("Si f(n) = f(n-1) + f(n-2), f(0)=0 y f(1)=1, ¿cuánto vale f(7)?", "13", "8", "21", "11"),
            Q("¿Cuánto es <b>11010</b> (binario) en decimal?", "26", "24", "22", "28"),
            Q("¿Qué estructura usa el algoritmo <b>BFS</b> para recorrer un grafo?", "Cola", "Pila", "Montículo", "Árbol AVL"),
            Q("¿Cuál de estos NO es un tipo de dato primitivo en Java?", "String", "int", "boolean", "char"),
        };

        // Categoría Maestro: las más difíciles
        static readonly Question[] hard =
        {
            Q("Complejidad promedio de <b>QuickSort</b>:", "O(n log n)", "O(n²)", "O(n)", "O(log n)"),
            Q("¿Cuántas aristas tiene un <b>árbol</b> con 12 nodos?", "11", "12", "13", "24"),
            Q("En complemento a 2 con 8 bits, ¿cómo se representa <b>-1</b>?", "11111111", "10000001", "00000001", "10000000"),
            Q("¿Cuál es el resultado de <b>5 & 3</b> (AND a nivel de bits)?", "1", "7", "2", "8"),
            Q("¿Qué propiedad de las transacciones garantiza que se aplican <b>todo o nada</b>?", "Atomicidad", "Consistencia", "Aislamiento", "Durabilidad"),
            Q("Un hash table con buena función de hash busca en tiempo promedio…", "O(1)", "O(n)", "O(log n)", "O(n log n)"),
            Q("¿Cuántos subconjuntos tiene un conjunto de <b>5</b> elementos?", "32", "25", "10", "120"),
            Q("¿Qué algoritmo encuentra el camino más corto con pesos <b>no negativos</b>?", "Dijkstra", "Kruskal", "DFS", "Prim"),
            Q("¿Cuánto es <b>5 << 2</b> (desplazamiento a la izquierda)?", "20", "10", "7", "25"),
            Q("¿De cuántas formas se pueden ordenar 4 libros distintos en un estante?", "24", "16", "12", "4"),
            Q("¿Qué patrón de diseño asegura que una clase tenga <b>una sola instancia</b>?", "Singleton", "Factory", "Observer", "Adapter"),
            Q("Un jefe tiene 900 de vida y cambia de fase cada tercio. ¿Con cuánta vida entra a la fase 3?", "300", "450", "600", "150"),
        };

        // Retos ligados a cada idea de investigación (se prefieren sobre los generales)
        static readonly Question[] ideaPlagas =
        {
            Q("Una foto de la hoja de <b>10 × 10</b> píxeles, ¿cuántos píxeles tiene?", "100", "20", "1000", "50"),
            Q("Un píxel en color RGB guarda cuántos canales?", "3", "1", "4", "8"),
            Q("Con 8 bits por canal, ¿cuántos valores distintos puede tener cada canal?", "256", "255", "128", "512"),
            Q("El modelo acertó en <b>45 de 50</b> hojas. ¿Qué precisión tiene?", "90%", "45%", "95%", "85%"),
            Q("El dron toma <b>30 fotos</b> de 2 MB cada una. ¿Cuántos MB ocupan?", "60 MB", "32 MB", "15 MB", "90 MB"),
            Q("Las fotos llegan una tras otra y se procesan en ese orden. ¿Qué estructura usarías?", "Cola", "Pila", "Árbol", "Grafo"),
        };

        static readonly Question[] ideaSensores =
        {
            Q("Un sensor mide el aire cada <b>5 minutos</b>. ¿Cuántas lecturas hace en un día?", "288", "144", "300", "240"),
            Q("Tres lecturas de PM2.5: <b>40, 50 y 60</b>. ¿Cuál es el promedio?", "50", "45", "150", "55"),
            Q("¿Qué protocolo ligero se usa mucho para enviar datos de sensores IoT?", "MQTT", "FTP", "SMTP", "POP3"),
            Q("Fallan <b>3 de 12</b> sensores. ¿Qué porcentaje sigue funcionando?", "75%", "25%", "80%", "70%"),
            Q("¿Cuántos bits tiene una dirección <b>IPv4</b>?", "32", "64", "128", "16"),
            Q("Para buscar rápido la última lectura de cada sensor por su id, ¿qué estructura conviene?", "Tabla hash", "Lista enlazada", "Pila", "Cola"),
        };

        static readonly Question[] ideaRutas =
        {
            Q("¿Qué algoritmo da el camino más corto entre dos paradas si las distancias no son negativas?", "Dijkstra", "Kruskal", "DFS", "Bubble sort"),
            Q("Si <b>6 paradas</b> están todas conectadas entre sí, ¿cuántas conexiones (aristas) hay?", "15", "30", "12", "36"),
            Q("Un bus debe visitar <b>4 paradas</b> en cualquier orden. ¿Cuántos órdenes posibles hay?", "24", "16", "12", "4"),
            Q("Complejidad de BFS sobre un grafo con V paradas y E conexiones:", "O(V + E)", "O(V · E)", "O(V²·E)", "O(log V)"),
            Q("¿Qué algoritmo construye el <b>árbol de expansión mínima</b> para unir todas las paradas con menos vía?", "Kruskal", "Dijkstra", "BFS", "Binaria"),
            Q("Un bus a <b>30 km/h</b> recorre 12 km. ¿Cuántos minutos tarda?", "24", "40", "36", "18"),
        };

        static Question Q(string text, params string[] options) => new Question { text = text, options = options };

        /// <summary>Pregunta según la categoría: 0 = Aprendiz (fáciles), 1 = Erudito, 2+ = Maestro.</summary>
        public static Question Random(int tier, out int correctIndex)
        {
            var themed = tier <= 0 ? ideaPlagas : tier == 1 ? ideaSensores : ideaRutas;
            if (UnityEngine.Random.value < 0.7f) return Pick(themed, 10 + tier, out correctIndex);
            var set = tier <= 0 ? pool : tier == 1 ? medium : hard;
            return Pick(set, tier, out correctIndex);
        }

        static readonly List<int> recent = new List<int>();

        /// <summary>Devuelve una pregunta al azar (evita repetir las últimas) con las opciones barajadas.</summary>
        public static Question Random(out int correctIndex) => Pick(pool, 0, out correctIndex);

        static Question Pick(Question[] set, int tier, out int correctIndex)
        {
            int idx;
            int guard = 0;
            do { idx = UnityEngine.Random.Range(0, set.Length); }
            while (recent.Contains(tier * 1000 + idx) && guard++ < 20);
            recent.Add(tier * 1000 + idx);
            if (recent.Count > 6) recent.RemoveAt(0);

            var src = set[idx];
            var shuffled = (string[])src.options.Clone();
            for (int i = shuffled.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }
            correctIndex = System.Array.IndexOf(shuffled, src.options[0]);
            return new Question { text = src.text, options = shuffled };
        }
    }
}
